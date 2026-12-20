"""Check the built TokenDB host through MCP stdio using only Python's standard library."""

import json
import os
from pathlib import Path
import queue
import subprocess
import sys
import threading


def collect(stream, output):
    """Membaca stdout di thread latar. Contoh: satu baris JSON-RPC masuk antrean."""
    for line in stream:
        output.put(line)
    output.put(None)


def send(process, message):
    """Menulis satu baris JSON-RPC. Contoh: kirim notifications/initialized tanpa menunggu balasan."""
    process.stdin.write(json.dumps({"jsonrpc": "2.0", **message}) + "\n")
    process.stdin.flush()


def request(process, output, request_id, method, params):
    """Mengirim permintaan, lalu membaca balasan dengan ID yang sama. Contoh: tools/list mengembalikan nama tool."""
    send(process, {"id": request_id, "method": method, "params": params})
    line = output.get(timeout=30)
    assert line is not None, "Host closed stdout before responding"
    response = json.loads(line)
    assert response.get("id") == request_id and "result" in response, response
    return response["result"]


def main():
    """Menjalankan discovery memakai katalog contoh. Contoh: list_tables untuk hr mengembalikan employee."""
    root = Path(__file__).resolve().parents[1]
    host = root / "src/TokenDB.Host/bin/Debug/net10.0/TokenDB.Host.dll"
    live = sys.argv[1:] == ["--live"]
    catalog = os.environ.get("TOKENDB_TEST_CATALOG") if live else None
    env = {**os.environ, "TOKENDB_TRANSPORT": "stdio", "TOKENDB_CATALOG_PATH": catalog or str(root / "config/catalog.example.json")}
    sql_server = json.loads(Path(env["TOKENDB_CATALOG_PATH"]).read_text())["sources"][0]["provider"] == "SqlServer"
    env.pop("TOKENDB_REDIS", None)
    env.pop("TOKENDB_REDIS_NAMESPACE", None)
    if live:
        assert env.get("TOKENDB_DB_HR"), "Set TOKENDB_DB_HR to the synthetic fixture connection first"
    else:
        env["TOKENDB_DB_HR"] = "InvalidConnectionProperty=SECRET_CANARY"
    output = queue.Queue()
    with subprocess.Popen(["dotnet", str(host)], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                          stderr=subprocess.PIPE, text=True, encoding="utf-8", env=env) as process:
        reader = threading.Thread(target=collect, args=(process.stdout, output), daemon=True)
        reader.start()
        try:
            init = request(process, output, 1, "initialize", {
                "protocolVersion": "2025-06-18", "capabilities": {},
                "clientInfo": {"name": "TokenDB smoke test", "version": "1"},
            })
            assert init["serverInfo"]["name"] == "TokenDB"
            send(process, {"method": "notifications/initialized"})
            tools = request(process, output, 2, "tools/list", {})["tools"]
            assert {tool["name"] for tool in tools} == {"list_sources", "list_tables", "describe_table", "create_scope", "close_scope", "query_data", "execute_sql"}
            sources = request(process, output, 3, "tools/call", {"name": "list_sources", "arguments": {}})
            assert sources["structuredContent"] == {"sources": ["hr"]}
            tables = request(process, output, 4, "tools/call", {"name": "list_tables", "arguments": {"source": "hr"}})
            assert tables["structuredContent"] == {"tables": ["employee", "attendance", "payload_limits"]}
            denied = request(process, output, 5, "tools/call", {"name": "describe_table",
                             "arguments": {"source": "hr", "table": "payroll"}})
            assert denied["isError"] and denied["structuredContent"] == {"code": "NOT_FOUND"}
            description = request(process, output, 6, "tools/call", {"name": "describe_table",
                                  "arguments": {"source": "hr", "table": "employee"}})
            if live:
                assert not description.get("isError"), description
                columns = description["structuredContent"]["columns"]
                assert [(col["name"], col["type"], col["action"]) for col in columns] == [
                    ("nik", "string", "TOKENIZE"), ("department", "string", "ALLOW")]
                assert columns[0]["tokenGroup"] == "NIK"
                check_queries(process, output, sql_server)
            else:
                assert description["isError"] and description["structuredContent"] == {"code": "METADATA_UNAVAILABLE"}
                assert "SECRET_CANARY" not in json.dumps(description)
            process.stdin.close()
            assert process.wait(timeout=5) == 0
            audit_lines = process.stderr.read().splitlines()
            if live:
                expected = [(1, 2), (1, 1), (0, 0), (0, 0), (0, 0), *(([(1, 2)]) if sql_server else []), (0, 0)]
                for line, (outcome, rows) in zip(audit_lines, expected, strict=True):
                    item = json.loads(line)
                    assert set(item) == {"requestId", "outcome", "policyVersion", "rowCount", "durationMs"}
                    assert item["outcome"] == outcome and item["rowCount"] == rows
                    assert "001234567890123" not in line and "CELL_CANARY" not in line
            else:
                assert not audit_lines, "Host wrote unexpected stderr output"
        finally:
            if process.poll() is None:
                process.kill()
    print("MCP stdio smoke passed" + (" (live database)" if live else " (synthetic failure)"))


def check_queries(process, output, sql_server):
    """Memastikan token tetap sama lintas tabel tanpa membocorkan ID. Contoh: token Engineering menemukan satu baris present."""
    scope = request(process, output, 7, "tools/call", {"name": "create_scope", "arguments": {}})
    scope_id = scope["structuredContent"]["scopeId"]
    employees = query(process, output, 8, scope_id, "employee", ["nik", "department"])
    rows = employees["structuredContent"]["rows"]
    token = {department: nik for nik, department in rows}["Engineering"]
    assert token.startswith("NIK_") and "001234567890123" not in json.dumps(employees)
    attendance = query(process, output, 9, scope_id, "attendance", ["employee_nik", "status"],
                       [{"column": "employee_nik", "operator": "eq", "valueKind": "token", "value": token}])
    assert attendance["structuredContent"]["rows"] == [[token, "present"]]
    denied = query(process, output, 10, scope_id, "employee", ["department"],
                   [{"column": "nik", "operator": "eq", "valueKind": "literal", "value": "0012345678901234"}])
    assert denied["isError"] and denied["structuredContent"] == {"code": "FILTER_FORBIDDEN"}
    assert "0012345678901234" not in json.dumps(denied)
    for request_id, value, code in [(11, "large_cell", "CELL_LIMIT_EXCEEDED"), (12, "large_result", "RESPONSE_LIMIT_EXCEEDED")]:
        oversized = query(process, output, request_id, scope_id, "payload_limits", ["payload"],
                          [{"column": "kind", "operator": "eq", "valueKind": "literal", "value": value}], limit=200)
        assert oversized["isError"] and oversized["structuredContent"] == {"code": code}, oversized
        assert "CELL_CANARY" not in json.dumps(oversized)
    arguments = {"scopeId": scope_id, "source": "hr", "sql": "SELECT nik, department FROM employee"}
    projected = request(process, output, 15, "tools/call", {"name": "execute_sql", "arguments": arguments})
    if sql_server:
        assert sorted(projected["structuredContent"]["rows"]) == sorted(rows)
        assert "001234567890123" not in json.dumps(projected)
    else:
        assert projected["isError"] and projected["structuredContent"] == {"code": "SQL_UNSUPPORTED"}
    closed = request(process, output, 13, "tools/call", {"name": "close_scope", "arguments": {"scopeId": scope_id}})
    assert closed["structuredContent"] == {"closed": True}
    expired = query(process, output, 14, scope_id, "employee", ["department"])
    assert expired["isError"] and expired["structuredContent"] == {"code": "SCOPE_EXPIRED"}


def query(process, output, request_id, scope_id, table, columns, filters=None, limit=100):
    """Mengirim query_data dengan scope dan proyeksi. Contoh: tabel employee memilih nik dan department."""
    args = {"source": "hr", "table": table, "columns": columns, "limit": limit}
    if filters is not None:
        args["filters"] = filters
    return request(process, output, request_id, "tools/call", {"name": "query_data",
                   "arguments": {"scopeId": scope_id, "query": args}})


if __name__ == "__main__":
    main()

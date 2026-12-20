WHENEVER SQLERROR EXIT SQL.SQLCODE
ALTER SESSION SET CONTAINER = FREEPDB1;
ALTER SESSION SET CURRENT_SCHEMA = TOKENDATA;
CREATE TABLE synthetic_employee ("nik" VARCHAR2(16) NOT NULL, "department" VARCHAR2(50), "salary" NUMBER(12,2), "internal_note" VARCHAR2(100));
INSERT INTO synthetic_employee VALUES ('0012345678901234', 'Engineering', 1, 'synthetic private note');
INSERT INTO synthetic_employee VALUES ('0012345678901235', 'Support', 2, NULL);
CREATE VIEW "approved_employee" AS SELECT "nik", "department", "salary", "internal_note" FROM synthetic_employee;
CREATE TABLE synthetic_attendance ("employee_nik" VARCHAR2(16) NOT NULL, "status" VARCHAR2(20) NOT NULL);
INSERT INTO synthetic_attendance VALUES ('0012345678901235', 'remote');
INSERT INTO synthetic_attendance VALUES ('0012345678901234', 'present');
INSERT INTO synthetic_attendance VALUES ('001234567890123', 'other');
CREATE VIEW "approved_attendance" AS SELECT "employee_nik", "status" FROM synthetic_attendance;
CREATE TABLE synthetic_payload_limits ("kind" VARCHAR2(20) NOT NULL, "payload" CLOB NOT NULL);
INSERT INTO synthetic_payload_limits VALUES ('large_cell', RPAD(TO_CLOB('CELL_CANARY'), 20000, 'x'));
INSERT INTO synthetic_payload_limits SELECT 'large_result', RPAD(TO_CLOB('x'), 16384, 'x') FROM dual CONNECT BY LEVEL <= 200;
CREATE VIEW "approved_payload_limits" AS SELECT "kind", "payload" FROM synthetic_payload_limits;
COMMIT;
EXIT

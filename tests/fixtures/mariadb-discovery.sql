USE tokendb;
CREATE TABLE synthetic_employee (nik varchar(16) NOT NULL, department varchar(50), salary decimal(12,2), internal_note varchar(100));
INSERT INTO synthetic_employee VALUES
    ('0012345678901234', 'Engineering', 1, 'synthetic private note'), ('0012345678901235', 'Support', 2, NULL);
CREATE VIEW approved_employee AS SELECT nik, department, salary, internal_note FROM synthetic_employee;

CREATE TABLE synthetic_attendance (employee_nik varchar(16) NOT NULL, status varchar(20) NOT NULL);
INSERT INTO synthetic_attendance VALUES
    ('0012345678901235', 'remote'), ('0012345678901234', 'present'), ('001234567890123', 'other');
CREATE VIEW approved_attendance AS SELECT employee_nik, status FROM synthetic_attendance;

CREATE TABLE synthetic_payload_limits (kind varchar(20) NOT NULL, payload mediumtext NOT NULL);
INSERT INTO synthetic_payload_limits VALUES ('large_cell', REPEAT('CELL_CANARY', 2000));
INSERT INTO synthetic_payload_limits SELECT 'large_result', REPEAT('x', 16384) FROM seq_1_to_200;
CREATE VIEW approved_payload_limits AS SELECT kind, payload FROM synthetic_payload_limits;

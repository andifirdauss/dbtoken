-- Run as an administrator in a fresh disposable test database, not production.
CREATE TABLE dbo.synthetic_employee (
    nik nvarchar(16) NOT NULL,
    department nvarchar(50) NULL,
    salary decimal(12, 2) NULL,
    internal_note nvarchar(100) NULL
);
GO
CREATE VIEW dbo.approved_employee AS
    SELECT nik, department, salary, internal_note FROM dbo.synthetic_employee;
GO
CREATE TABLE dbo.synthetic_attendance (
    employee_nik nvarchar(16) NOT NULL,
    status nvarchar(20) NOT NULL
);
INSERT dbo.synthetic_employee (nik, department, salary, internal_note) VALUES
    ('0012345678901234', 'Engineering', 1, 'synthetic private note'), ('0012345678901235', 'Support', 2, NULL);
INSERT dbo.synthetic_attendance (employee_nik, status) VALUES
    ('0012345678901235', 'remote'), ('0012345678901234', 'present'), ('001234567890123', 'other');
GO
CREATE VIEW dbo.approved_attendance AS SELECT employee_nik, status FROM dbo.synthetic_attendance;
GO
-- Grant the dedicated test database user SELECT only on dbo.approved_employee and dbo.approved_attendance.

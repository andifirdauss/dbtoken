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
-- Grant the dedicated test database user SELECT only on dbo.approved_employee.
-- Example after provisioning the user: GRANT SELECT ON dbo.approved_employee TO tokendb_discovery;

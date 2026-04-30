using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.SqlClient;

namespace ConsoleApp2.Data;

public static class Db
{
    public const string DefaultConnectionString =
        "Server=localhost,1433;Database=ConsoleApp2Db;User Id=sa;Password=Your_password123!;TrustServerCertificate=True;Encrypt=False;";

    public static string ConnectionString =>
        Environment.GetEnvironmentVariable("CONSOLEAPP2_DB") ?? DefaultConnectionString;

    public static SqlConnection Open()
    {
        var conn = new SqlConnection(ConnectionString);
        conn.Open();
        return conn;
    }

    public static async Task EnsureSchemaAsync()
    {
        var builder = new SqlConnectionStringBuilder(ConnectionString);
        var dbName = builder.InitialCatalog;
        if (!Regex.IsMatch(dbName, "^[A-Za-z0-9_]+$"))
            throw new InvalidOperationException($"Refusing to create database with unsafe name: {dbName}");

        builder.InitialCatalog = "master";
        await using (var master = new SqlConnection(builder.ConnectionString))
        {
            await master.OpenAsync();
            await master.ExecuteAsync($"IF DB_ID('{dbName}') IS NULL CREATE DATABASE [{dbName}];");
        }

        await using var conn = new SqlConnection(ConnectionString);
        await conn.OpenAsync();
        await conn.ExecuteAsync("""
            IF OBJECT_ID('dbo.Users','U') IS NULL
            BEGIN
                CREATE TABLE dbo.Users (
                    Id        INT IDENTITY(1,1) PRIMARY KEY,
                    UserName  NVARCHAR(100) NOT NULL,
                    Email     NVARCHAR(255) NOT NULL,
                    FullName  NVARCHAR(200) NOT NULL,
                    CreatedAt DATETIME2     NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT SYSUTCDATETIME()
                );
                CREATE INDEX IX_Users_Email ON dbo.Users(Email);
            END
            """);
    }
}

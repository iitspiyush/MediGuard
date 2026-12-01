using MediGuard.Application;
using MediGuard.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Tests.Support;

/// <summary>
/// A real relational database (SQLite in memory) for tests, so constraints, query
/// filters and JSON columns behave as they would on SQL Server.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public TestDatabase()
    {
        _connection.Open();
        using var context = CreateContext(new TestUser());
        context.Database.EnsureCreated();
    }

    public MediGuardDbContext CreateContext(ICurrentUser user) =>
        new(new DbContextOptionsBuilder<MediGuardDbContext>().UseSqlite(_connection).Options, user);

    public void Dispose() => _connection.Dispose();
}

public sealed class TestUser(string? userId = "test-user", int? organisationId = null, params string[] roles) : ICurrentUser
{
    public string? UserId { get; } = userId;
    public int? OrganisationId { get; } = organisationId;
    public bool IsInRole(string role) => roles.Contains(role);
}

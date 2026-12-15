using LeaveManagement.Api.Data;
using LeaveManagement.Api.Exceptions;
using LeaveManagement.Api.Models;
using LeaveManagement.Api.Services;
using Xunit;

namespace LeaveManagement.Tests;

public class LeaveRequestsTests : IClassFixture<TestDatabase>
{
    private readonly TestDatabase _database;

    public LeaveRequestsTests(TestDatabase database)
    {
        _database = database;
    }

    [Fact]
    public async Task Create_WithinQuota_Succeeds()
    {
        // Arrange
        using var db = _database.NewDb();
        var emp = new Employee { Name = "Test Emp", AnnualQuota = 20 };
        db.Employees.Add(emp);
        db.SaveChanges();

        var service = new LeaveRequestService(db);

        // Act: request 3 days, well within the quota.
        var created = await service.CreateAsync(new CreateLeaveRequestDto
        {
            EmployeeId = emp.Id,
            Type = LeaveType.Vacation,
            StartDate = new DateTime(2026, 3, 1),
            EndDate = new DateTime(2026, 3, 3)
        });

        // Assert
        Assert.Equal(3, created.Days);
        Assert.Single(db.LeaveRequests);
    }

    [Fact]
    public async Task Create_ExceedingRemainingQuota_IsRejected()
    {
        // Arrange: 18 of 20 days already approved this year.
        using var db = _database.NewDb();
        var emp = SeedEmployeeWithApprovedVacation(db, quota: 20, usedDays: 18, year: 2026);
        var service = new LeaveRequestService(db);

        // Act: 3 more days would make 21 > 20.
        var act = () => service.CreateAsync(new CreateLeaveRequestDto
        {
            EmployeeId = emp.Id,
            Type = LeaveType.Vacation,
            StartDate = new DateTime(2026, 3, 1),
            EndDate = new DateTime(2026, 3, 3)
        });

        // Assert: rejected, and nothing new was stored.
        await Assert.ThrowsAsync<DomainValidationException>(act);
        Assert.Single(db.LeaveRequests);
    }

    [Fact]
    public async Task Create_ExactlyRemainingQuota_Succeeds()
    {
        using var db = _database.NewDb();
        var emp = SeedEmployeeWithApprovedVacation(db, quota: 20, usedDays: 18, year: 2026);
        var service = new LeaveRequestService(db);

        // 18 + 2 = 20 — exactly the quota, which is allowed.
        await service.CreateAsync(new CreateLeaveRequestDto
        {
            EmployeeId = emp.Id,
            Type = LeaveType.Vacation,
            StartDate = new DateTime(2026, 3, 1),
            EndDate = new DateTime(2026, 3, 2)
        });

        Assert.Equal(2, db.LeaveRequests.Count());
    }

    [Fact]
    public async Task Create_ApprovedDaysFromPreviousYear_DoNotCount()
    {
        using var db = _database.NewDb();
        var emp = SeedEmployeeWithApprovedVacation(db, quota: 20, usedDays: 18, year: 2025);
        var service = new LeaveRequestService(db);

        // Last year's 18 days must not reduce this year's balance.
        var created = await service.CreateAsync(new CreateLeaveRequestDto
        {
            EmployeeId = emp.Id,
            Type = LeaveType.Vacation,
            StartDate = new DateTime(2026, 3, 1),
            EndDate = new DateTime(2026, 3, 5)
        });

        Assert.Equal(5, created.Days);
    }

    [Fact]
    public async Task Create_EndBeforeStart_IsRejected()
    {
        using var db = _database.NewDb();
        var emp = new Employee { Name = "Test Emp", AnnualQuota = 20 };
        db.Employees.Add(emp);
        db.SaveChanges();
        var service = new LeaveRequestService(db);

        // A reversed range used to produce negative days.
        var act = () => service.CreateAsync(new CreateLeaveRequestDto
        {
            EmployeeId = emp.Id,
            Type = LeaveType.Vacation,
            StartDate = new DateTime(2026, 3, 10),
            EndDate = new DateTime(2026, 3, 1)
        });

        await Assert.ThrowsAsync<DomainValidationException>(act);
        Assert.Empty(db.LeaveRequests);
    }

    [Fact]
    public async Task Create_UnknownEmployee_IsNotFound()
    {
        using var db = _database.NewDb();
        var service = new LeaveRequestService(db);

        var act = () => service.CreateAsync(new CreateLeaveRequestDto
        {
            EmployeeId = 999,
            Type = LeaveType.Vacation,
            StartDate = new DateTime(2026, 3, 1),
            EndDate = new DateTime(2026, 3, 1)
        });

        await Assert.ThrowsAsync<NotFoundException>(act);
    }

    private static Employee SeedEmployeeWithApprovedVacation(
        LeaveDbContext db, int quota, int usedDays, int year)
    {
        var emp = new Employee { Name = "Test Emp", AnnualQuota = quota };
        db.Employees.Add(emp);
        db.SaveChanges();

        var start = new DateTime(year, 1, 1);
        db.LeaveRequests.Add(new LeaveRequest
        {
            EmployeeId = emp.Id,
            Type = LeaveType.Vacation,
            StartDate = start,
            EndDate = start.AddDays(usedDays - 1),
            Days = usedDays,
            Status = LeaveStatus.Approved
        });
        db.SaveChanges();
        return emp;
    }
}

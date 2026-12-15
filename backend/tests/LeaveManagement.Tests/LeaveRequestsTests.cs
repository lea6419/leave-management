using LeaveManagement.Api.Controllers;
using LeaveManagement.Api.Data;
using LeaveManagement.Api.Models;
using Microsoft.AspNetCore.Mvc;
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
    public void Create_WithinQuota_Succeeds()
    {
        // Arrange
        using var db = _database.NewDb();
        var emp = new Employee { Name = "Test Emp", AnnualQuota = 20 };
        db.Employees.Add(emp);
        db.SaveChanges();

        var controller = new LeaveRequestsController(db);

        // Act: request 3 days, well within the quota.
        var result = controller.Create(new CreateLeaveRequestDto
        {
            EmployeeId = emp.Id,
            Type = LeaveType.Vacation,
            StartDate = new DateTime(2026, 3, 1),
            EndDate = new DateTime(2026, 3, 3)
        });

        // Assert
        Assert.IsType<OkObjectResult>(result);
        Assert.Single(db.LeaveRequests);
    }

    [Fact]
    public void Create_ExceedingRemainingQuota_IsRejected()
    {
        // Arrange: 18 of 20 days already approved this year.
        using var db = _database.NewDb();
        var emp = SeedEmployeeWithApprovedVacation(db, quota: 20, usedDays: 18, year: 2026);
        var controller = new LeaveRequestsController(db);

        // Act: 3 more days would make 21 > 20.
        var result = controller.Create(new CreateLeaveRequestDto
        {
            EmployeeId = emp.Id,
            Type = LeaveType.Vacation,
            StartDate = new DateTime(2026, 3, 1),
            EndDate = new DateTime(2026, 3, 3)
        });

        // Assert: rejected, and nothing new was stored.
        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Single(db.LeaveRequests);
    }

    [Fact]
    public void Create_ExactlyRemainingQuota_Succeeds()
    {
        using var db = _database.NewDb();
        var emp = SeedEmployeeWithApprovedVacation(db, quota: 20, usedDays: 18, year: 2026);
        var controller = new LeaveRequestsController(db);

        // 18 + 2 = 20 — exactly the quota, which is allowed.
        var result = controller.Create(new CreateLeaveRequestDto
        {
            EmployeeId = emp.Id,
            Type = LeaveType.Vacation,
            StartDate = new DateTime(2026, 3, 1),
            EndDate = new DateTime(2026, 3, 2)
        });

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(2, db.LeaveRequests.Count());
    }

    [Fact]
    public void Create_ApprovedDaysFromPreviousYear_DoNotCount()
    {
        using var db = _database.NewDb();
        var emp = SeedEmployeeWithApprovedVacation(db, quota: 20, usedDays: 18, year: 2025);
        var controller = new LeaveRequestsController(db);

        // Last year's 18 days must not reduce this year's balance.
        var result = controller.Create(new CreateLeaveRequestDto
        {
            EmployeeId = emp.Id,
            Type = LeaveType.Vacation,
            StartDate = new DateTime(2026, 3, 1),
            EndDate = new DateTime(2026, 3, 5)
        });

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public void Create_EndBeforeStart_IsRejected()
    {
        using var db = _database.NewDb();
        var emp = new Employee { Name = "Test Emp", AnnualQuota = 20 };
        db.Employees.Add(emp);
        db.SaveChanges();
        var controller = new LeaveRequestsController(db);

        // A reversed range used to produce negative days.
        var result = controller.Create(new CreateLeaveRequestDto
        {
            EmployeeId = emp.Id,
            Type = LeaveType.Vacation,
            StartDate = new DateTime(2026, 3, 10),
            EndDate = new DateTime(2026, 3, 1)
        });

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(db.LeaveRequests);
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

using LeaveManagement.Api.Data;
using LeaveManagement.Api.Exceptions;
using LeaveManagement.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Api.Services;

// Business rules and validation for leave requests, moved out of the controller.
// Works on the DbContext directly: DbSet is already a repository and DbContext is
// already a unit of work, so no extra layer in between.
public class LeaveRequestService(LeaveDbContext db)
{
    public Task<List<LeaveRequest>> GetAllAsync() =>
        db.LeaveRequests
            .Include(r => r.Employee)
            .OrderByDescending(r => r.StartDate)
            .ToListAsync();

    public Task<List<LeaveRequest>> SearchByEmployeeNameAsync(string name)
    {
        // Moved here unchanged from the controller. Known issue (SQL injection), fixed in its own step.
        var sql = "SELECT * FROM \"LeaveRequests\" WHERE \"EmployeeId\" IN " +
                  "(SELECT \"Id\" FROM \"Employees\" WHERE \"Name\" LIKE '%" + name + "%')";

        return db.LeaveRequests
            .FromSqlRaw(sql)
            .ToListAsync();
    }

    /// <exception cref="NotFoundException">The employee does not exist.</exception>
    /// <exception cref="DomainValidationException">Invalid dates or not enough balance.</exception>
    public async Task<LeaveRequest> CreateAsync(CreateLeaveRequestDto dto)
    {
        var employee = await db.Employees.FirstOrDefaultAsync(e => e.Id == dto.EmployeeId)
            ?? throw new NotFoundException("Employee not found");

        if (dto.EndDate.Date < dto.StartDate.Date)
            throw new DomainValidationException("End date must not be before start date");

        var days = (dto.EndDate.Date - dto.StartDate.Date).Days + 1;

        if (dto.Type == LeaveType.Vacation)
        {
            // Vacation days already approved in the same calendar year as the request.
            var year = dto.StartDate.Year;
            var used = await db.LeaveRequests
                .Where(r => r.EmployeeId == dto.EmployeeId
                            && r.Type == LeaveType.Vacation
                            && r.Status == LeaveStatus.Approved
                            && r.StartDate.Year == year)
                .SumAsync(r => r.Days);

            // The request must fit in what is left of the quota, not in the whole quota.
            if (used + days > employee.AnnualQuota)
                throw new DomainValidationException("Not enough vacation balance");
        }

        var request = new LeaveRequest
        {
            EmployeeId = dto.EmployeeId,
            Type = dto.Type,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            Days = days,
            Status = LeaveStatus.Pending
        };

        db.LeaveRequests.Add(request);
        await db.SaveChangesAsync();

        return request;
    }
}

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
            var used = await GetApprovedVacationDaysAsync(dto.EmployeeId, dto.StartDate.Year);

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

    /// <exception cref="NotFoundException">The leave request does not exist.</exception>
    /// <exception cref="ConflictException">The request was already approved or rejected.</exception>
    /// <exception cref="DomainValidationException">Approving it would exceed the vacation quota.</exception>
    public async Task<LeaveRequest> ApproveAsync(int id)
    {
        // Two approvals for the same employee must not both pass the balance check and
        // together exceed the quota. The read-check-update below runs in one transaction,
        // and on PostgreSQL it first locks the employee's row: concurrent approvals for
        // that employee wait in line, and each one sees what the previous one committed.
        // SQLite has no row locks; there the transaction itself takes the database write
        // lock when it begins, which serializes all approvals (coarser, same result).
        await using var transaction = await db.Database.BeginTransactionAsync();

        var employeeId = await db.LeaveRequests
            .Where(r => r.Id == id)
            .Select(r => (int?)r.EmployeeId)
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException("Leave request not found");

        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM \"Employees\" WHERE \"Id\" = {employeeId} FOR UPDATE");

        // Read the request only after the lock, so its status is current.
        var request = await db.LeaveRequests
            .Include(r => r.Employee)
            .FirstOrDefaultAsync(r => r.Id == id)
            ?? throw new NotFoundException("Leave request not found");

        if (request.Status != LeaveStatus.Pending)
            throw new ConflictException($"Leave request is already {request.Status.ToString().ToLowerInvariant()}");

        // Balance is checked again here: other requests may have been approved since this one was submitted.
        if (request.Type == LeaveType.Vacation)
        {
            var used = await GetApprovedVacationDaysAsync(request.EmployeeId, request.StartDate.Year);
            if (used + request.Days > request.Employee!.AnnualQuota)
                throw new DomainValidationException("Not enough vacation balance");
        }

        request.Status = LeaveStatus.Approved;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return request;
    }

    // Vacation days already approved for the employee in the given calendar year.
    private Task<int> GetApprovedVacationDaysAsync(int employeeId, int year) =>
        db.LeaveRequests
            .Where(r => r.EmployeeId == employeeId
                        && r.Type == LeaveType.Vacation
                        && r.Status == LeaveStatus.Approved
                        && r.StartDate.Year == year)
            .SumAsync(r => r.Days);
}

using LeaveManagement.Api.Data;
using LeaveManagement.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Api.Services;

public class EmployeeService(LeaveDbContext db)
{
    public Task<List<Employee>> GetAllAsync() => db.Employees.ToListAsync();
}

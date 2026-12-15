using LeaveManagement.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace LeaveManagement.Api.Controllers;

// Read-only lookup so the UI can offer an employee picker.
[ApiController]
[Route("api/employees")]
public class EmployeesController(EmployeeService service) : ControllerBase
{
    // GET /api/employees
    [HttpGet]
    public async Task<IActionResult> GetAll() =>
        Ok(await service.GetAllAsync());
}

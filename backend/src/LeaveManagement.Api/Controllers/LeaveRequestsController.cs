using LeaveManagement.Api.Models;
using LeaveManagement.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace LeaveManagement.Api.Controllers;

// Thin HTTP layer: business rules live in LeaveRequestService,
// and errors are mapped to status codes by DomainExceptionHandler.
[ApiController]
[Route("api/leave-requests")]
public class LeaveRequestsController(LeaveRequestService service) : ControllerBase
{
    // GET /api/leave-requests
    [HttpGet]
    public async Task<IActionResult> GetAll() =>
        Ok(await service.GetAllAsync());

    // GET /api/leave-requests/search?name=Dana
    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string name) =>
        Ok(await service.SearchByEmployeeNameAsync(name));

    // POST /api/leave-requests
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateLeaveRequestDto dto) =>
        Ok(await service.CreateAsync(dto));
}

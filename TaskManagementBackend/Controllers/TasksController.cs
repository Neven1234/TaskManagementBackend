using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManagementBackend.Application.Common.Exceptions;
using TaskManagementBackend.Application.DTOs.Tasks;
using TaskManagementBackend.Application.Interfaces;
using TaskManagementBackend.Application.Services;

namespace TaskManagementBackend.Controllers;

[ApiController]
[Route("api/tasks")]
[Authorize]
public class TasksController : ControllerBase
{
    private readonly TaskService _tasks;
    private readonly ICurrentUser _currentUser;

    public TasksController(TaskService tasks, ICurrentUser currentUser)
    {
        _tasks = tasks;
        _currentUser = currentUser;
    }

    private Guid CurrentUserId => _currentUser.UserId ?? throw new UnauthorizedException();

    [HttpPost]
    public async Task<ActionResult<TaskResponse>> Create([FromBody] CreateTaskRequest request, CancellationToken ct)
    {
        var created = await _tasks.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpGet]
    public async Task<ActionResult<List<TaskResponse>>> GetAll(CancellationToken ct)
        => Ok(await _tasks.GetAllForUserAsync(CurrentUserId, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TaskResponse>> GetById(Guid id, CancellationToken ct)
        => Ok(await _tasks.GetByIdForUserAsync(id, CurrentUserId, ct));

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<TaskResponse>> UpdateStatus(Guid id, [FromBody] UpdateTaskStatusRequest request, CancellationToken ct)
        => Ok(await _tasks.UpdateStatusAsync(id, CurrentUserId, request, ct));
}

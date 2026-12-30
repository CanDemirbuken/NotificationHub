using Microsoft.AspNetCore.Mvc;
using NotificationHub.Core.DTOs.Requests;
using NotificationHub.Core.DTOs.Responses;
using NotificationHub.Core.Exceptions;
using NotificationHub.Core.Interfaces;
using System.ComponentModel.DataAnnotations;

namespace NotificationHub.API.Controllers;

[Route("api/[controller]")]
[ApiController]
public sealed class NotificationsController(INotificationService notificationService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<CreateNotificationResponse>> CreateAsync([FromBody] CreateNotificationRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await notificationService.CreateAsync(request, cancellationToken);

            return AcceptedAtAction(
                nameof(GetByIdAsync),
                new { id = response.Id },
                response);
        }
        catch (ValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet]
    public async Task<ActionResult<List<NotificationResponse>>> GetAllAsync(CancellationToken cancellationToken)
    {
        var response = await notificationService.GetAllAsync(cancellationToken);

        return Ok(response);
    }

    [HttpGet("{id:guid}")]
    [ActionName(nameof(GetByIdAsync))]
    public async Task<ActionResult<NotificationDetailResponse>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var response = await notificationService.GetByIdAsync(id, cancellationToken);

        if (response is null)
            return NotFound();

        return Ok(response);
    }

    [HttpPost("{id:guid}/retry")]
    public async Task<ActionResult<CreateNotificationResponse>> RetryAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var response = await notificationService.RetryAsync(id, cancellationToken);

            if (response is null)
                return NotFound();

            return AcceptedAtAction(
                nameof(GetByIdAsync),
                new { id = response.Id },
                response);
        }
        catch (NotificationRetryConflictException ex)
        {
            return Conflict(ex.Message);
        }
    }
}
using NotificationHub.Core.DTOs.Requests;
using NotificationHub.Core.DTOs.Responses;

namespace NotificationHub.Core.Interfaces;

public interface INotificationService
{
    Task<CreateNotificationResponse> CreateAsync(CreateNotificationRequest request, CancellationToken cancellationToken = default);
    Task<List<NotificationResponse>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<NotificationDetailResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CreateNotificationResponse?> RetryAsync(Guid id, CancellationToken cancellationToken = default);
}
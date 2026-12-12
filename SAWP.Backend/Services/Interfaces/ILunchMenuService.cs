using Core.DTOs;
using Core.Enums;

namespace Services.Interfaces;

public interface ILunchMenuService
{
    // Dish library
    Task<ApiResponse<List<DishDto>>> GetDishesAsync(
        DishCategory? category = null,
        string? search = null,
        bool includeInactive = false,
        CancellationToken cancellationToken = default);

    Task<ApiResponse<DishDto>> CreateDishAsync(int userId, UpsertDishRequestDto request, CancellationToken cancellationToken = default);
    Task<ApiResponse<BatchCreateDishesResultDto>> CreateDishesBatchAsync(int userId, BatchCreateDishesRequestDto request, CancellationToken cancellationToken = default);
    Task<ApiResponse<DishDto>> UpdateDishAsync(int dishId, int userId, UpsertDishRequestDto request, CancellationToken cancellationToken = default);
    Task<ApiResponse<bool>> DeleteDishAsync(int dishId, int userId, CancellationToken cancellationToken = default);

    // Weekly menu templates
    Task<ApiResponse<List<WeeklyMenuTemplateDto>>> GetTemplatesAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<ApiResponse<WeeklyMenuTemplateDto>> CreateTemplateAsync(int userId, UpsertWeeklyMenuTemplateRequestDto request, CancellationToken cancellationToken = default);
    Task<ApiResponse<WeeklyMenuTemplateDto>> UpdateTemplateAsync(int templateId, int userId, UpsertWeeklyMenuTemplateRequestDto request, CancellationToken cancellationToken = default);
    Task<ApiResponse<bool>> DeleteTemplateAsync(int templateId, int userId, CancellationToken cancellationToken = default);
    Task<ApiResponse<ApplyMenuTemplateResultDto>> ApplyTemplateAsync(int templateId, int userId, ApplyMenuTemplateRequestDto request, CancellationToken cancellationToken = default);
}

using System.Text;
using Core.Common;
using Core.Configuration;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Services.Interfaces;

namespace Services.Implementations;

public class LunchMenuService : ILunchMenuService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISchoolClock _clock;
    private readonly SchoolOptions _options;
    private readonly IAuditService _auditService;

    private static readonly TimeSpan MinCutoffTime = new(6, 0, 0);
    private static readonly TimeSpan MaxCutoffTime = new(11, 0, 0);

    public LunchMenuService(
        IUnitOfWork unitOfWork,
        ISchoolClock clock,
        IOptions<SchoolOptions> options,
        IAuditService auditService)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _options = options.Value;
        _auditService = auditService;
    }

    // ==================== SHARED HELPERS ====================

    public static DishDto MapDishDto(Dish dish)
    {
        return new DishDto
        {
            Id = dish.Id,
            Name = dish.Name,
            Category = dish.Category,
            IsActive = dish.IsActive,
            UpdatedAt = UtcDateTimeHelper.Normalize(dish.UpdatedAt)
        };
    }

    public static DishSummaryDto MapDishSummaryDto(Dish dish)
    {
        return new DishSummaryDto
        {
            Id = dish.Id,
            Name = dish.Name,
            Category = dish.Category
        };
    }

    /// <summary>
    /// The one menu of a service day, in serving order. Every registered student gets this same lunch.
    /// </summary>
    public static List<DishSummaryDto> BuildDayDishes(IEnumerable<LunchServiceDayDish>? dayDishes)
    {
        var result = new List<DishSummaryDto>();
        if (dayDishes == null)
        {
            return result;
        }

        var ordered = dayDishes
            .Where(dayDish => dayDish.Dish != null)
            .OrderBy(dayDish => dayDish.SortOrder)
            .ThenBy(dayDish => dayDish.Id);
        foreach (var dayDish in ordered)
        {
            result.Add(MapDishSummaryDto(dayDish.Dish));
        }
        return result;
    }

    /// <summary>
    /// The dish names of the day joined with commas, cut to the length of the service day's remarks column.
    /// Returns null when the day has no dish.
    /// </summary>
    public static string? BuildSummaryRemarks(List<DishSummaryDto> dishes, int maxLength = 250)
    {
        if (dishes.Count == 0)
        {
            return null;
        }

        var names = new List<string>();
        foreach (var dish in dishes)
        {
            names.Add(dish.Name);
        }
        var joined = string.Join(", ", names);
        if (joined.Length <= maxLength)
        {
            return joined;
        }
        return joined.Substring(0, maxLength);
    }

    // ==================== 1. THƯ VIỆN MÓN ĂN ====================

    public async Task<ApiResponse<List<DishDto>>> GetDishesAsync(
        DishCategory? category = null,
        string? search = null,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var dishRepo = _unitOfWork.Repository<Dish>();
        if (dishRepo == null) return ApiResponse<List<DishDto>>.Ok(new List<DishDto>());

        var query = dishRepo.Query();
        if (!includeInactive)
        {
            query = query.Where(d => d.IsActive);
        }
        if (category.HasValue)
        {
            query = query.Where(d => d.Category == category.Value);
        }

        var list = await query
            .OrderBy(d => d.Category)
            .ThenBy(d => d.Name)
            .ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = NormalizeDishLookupKey(search);
            list = list.Where(d => NormalizeDishLookupKey(d.Name).Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return ApiResponse<List<DishDto>>.Ok(list.Select(MapDishDto).ToList());
    }

    private const int MaxDishNameLength = 120;
    private const int MaxBatchDishCount = 100;

    private static string NormalizeDishLookupKey(string value)
        => value.Trim().Normalize(NormalizationForm.FormC);

    private static string? ValidateSingleDishName(string? rawName, out string trimmedName)
    {
        trimmedName = (rawName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedName) || trimmedName.Length > MaxDishNameLength)
        {
            return $"Tên món ăn không được để trống và tối đa {MaxDishNameLength} ký tự.";
        }
        if (TextValidationHelper.ContainsUnsafeHtmlOrScript(trimmedName))
        {
            return "Tên món ăn không được chứa thẻ HTML, ký tự '<', '>' hoặc mã kịch bản.";
        }
        return null;
    }

    public async Task<ApiResponse<DishDto>> CreateDishAsync(int userId, UpsertDishRequestDto request, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(typeof(DishCategory), request.Category))
        {
            return ApiResponse<DishDto>.Fail(SystemMessages.MSG01, new List<string> { "Nhóm món ăn không hợp lệ." });
        }

        var nameError = ValidateSingleDishName(request.Name, out var name);
        if (nameError != null)
        {
            return ApiResponse<DishDto>.Fail(SystemMessages.MSG01, new List<string> { nameError });
        }

        var dishRepo = _unitOfWork.Repository<Dish>();
        var candidateKey = NormalizeDishLookupKey(name);
        var existingNames = await dishRepo.Query().Select(d => d.Name).ToListAsync(cancellationToken);
        var exists = existingNames.Any(existing =>
            string.Equals(NormalizeDishLookupKey(existing), candidateKey, StringComparison.OrdinalIgnoreCase));
        if (exists)
        {
            return ApiResponse<DishDto>.Fail(SystemMessages.MSG09, new List<string> { $"Món ăn \"{name}\" đã tồn tại trong thư viện." });
        }

        var now = DateTime.UtcNow;
        var entity = new Dish
        {
            Name = name,
            Category = request.Category,
            IsActive = request.IsActive,
            CreatedAt = now,
            UpdatedAt = now
        };

        await dishRepo.AddAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _auditService.LogActionAsync(
            userId > 0 ? userId : null,
            AuditActions.LunchDishCreate,
            nameof(Dish),
            entity.Id.ToString(),
            null,
            new { entity.Name, entity.Category },
            null,
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ApiResponse<DishDto>.Ok(MapDishDto(entity), "Đã thêm món ăn mới vào thư viện.");
    }

    public async Task<ApiResponse<BatchCreateDishesResultDto>> CreateDishesBatchAsync(
        int userId,
        BatchCreateDishesRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request == null || !Enum.IsDefined(typeof(DishCategory), request.Category))
        {
            return ApiResponse<BatchCreateDishesResultDto>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Nhóm món ăn không hợp lệ." });
        }

        var cleanedNames = (request.Names ?? new List<string>())
            .Select(raw => (raw ?? string.Empty).Trim())
            .Where(trimmed => !string.IsNullOrWhiteSpace(trimmed))
            .ToList();

        if (cleanedNames.Count == 0)
        {
            return ApiResponse<BatchCreateDishesResultDto>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Vui lòng nhập ít nhất một tên món ăn." });
        }

        if (cleanedNames.Count > MaxBatchDishCount)
        {
            return ApiResponse<BatchCreateDishesResultDto>.Fail(
                SystemMessages.MSG01,
                new List<string> { $"Mỗi lần chỉ nhập tối đa {MaxBatchDishCount} món ăn." });
        }

        foreach (var candidate in cleanedNames)
        {
            var err = ValidateSingleDishName(candidate, out _);
            if (err != null)
            {
                return ApiResponse<BatchCreateDishesResultDto>.Fail(
                    SystemMessages.MSG01,
                    new List<string> { err });
            }
        }

        var dishRepo = _unitOfWork.Repository<Dish>();
        var existingNames = await dishRepo.Query().Select(d => d.Name).ToListAsync(cancellationToken);
        var knownKeys = new HashSet<string>(
            existingNames.Select(NormalizeDishLookupKey),
            StringComparer.OrdinalIgnoreCase);
        var skippedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var now = DateTime.UtcNow;
        var createdEntities = new List<Dish>();
        var skippedExistingNames = new List<string>();

        foreach (var candidate in cleanedNames)
        {
            var key = NormalizeDishLookupKey(candidate);
            if (!knownKeys.Add(key))
            {
                if (skippedKeys.Add(key))
                {
                    skippedExistingNames.Add(candidate);
                }
                continue;
            }

            var entity = new Dish
            {
                Name = candidate,
                Category = request.Category,
                IsActive = request.IsActive,
                CreatedAt = now,
                UpdatedAt = now
            };
            await dishRepo.AddAsync(entity, cancellationToken);
            createdEntities.Add(entity);
        }

        if (createdEntities.Count > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            foreach (var entity in createdEntities)
            {
                await _auditService.LogActionAsync(
                    userId > 0 ? userId : null,
                    AuditActions.LunchDishCreate,
                    nameof(Dish),
                    entity.Id.ToString(),
                    null,
                    new { entity.Name, entity.Category },
                    null,
                    cancellationToken);
            }
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var resultDto = new BatchCreateDishesResultDto
        {
            CreatedDishes = createdEntities.Select(MapDishDto).ToList(),
            SkippedExistingNames = skippedExistingNames
        };

        var message = createdEntities.Count > 0 && skippedExistingNames.Count > 0
            ? $"Đã thêm {createdEntities.Count} món mới và bỏ qua {skippedExistingNames.Count} món trùng tên."
            : createdEntities.Count > 0
                ? $"Đã thêm {createdEntities.Count} món ăn mới vào thư viện."
                : $"Tất cả {skippedExistingNames.Count} món ăn đều đã có trong thư viện.";

        return ApiResponse<BatchCreateDishesResultDto>.Ok(resultDto, message);
    }

    public async Task<ApiResponse<DishDto>> UpdateDishAsync(int dishId, int userId, UpsertDishRequestDto request, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(typeof(DishCategory), request.Category))
        {
            return ApiResponse<DishDto>.Fail(SystemMessages.MSG01, new List<string> { "Nhóm món ăn không hợp lệ." });
        }

        var nameError = ValidateSingleDishName(request.Name, out var name);
        if (nameError != null)
        {
            return ApiResponse<DishDto>.Fail(SystemMessages.MSG01, new List<string> { nameError });
        }

        var dishRepo = _unitOfWork.Repository<Dish>();
        var entity = await dishRepo.Query().FirstOrDefaultAsync(d => d.Id == dishId, cancellationToken);
        if (entity == null)
        {
            return ApiResponse<DishDto>.Fail(SystemMessages.MSG11, new List<string> { "Không tìm thấy món ăn." });
        }

        var candidateKey = NormalizeDishLookupKey(name);
        var otherNames = await dishRepo.Query()
            .Where(d => d.Id != dishId)
            .Select(d => d.Name)
            .ToListAsync(cancellationToken);
        var duplicate = otherNames.Any(existing =>
            string.Equals(NormalizeDishLookupKey(existing), candidateKey, StringComparison.OrdinalIgnoreCase));
        if (duplicate)
        {
            return ApiResponse<DishDto>.Fail(SystemMessages.MSG09, new List<string> { $"Món ăn \"{name}\" đã tồn tại." });
        }

        var oldVal = new { entity.Name, entity.Category, entity.IsActive };

        entity.Name = name;
        entity.Category = request.Category;
        entity.IsActive = request.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;

        await _auditService.LogActionAsync(
            userId > 0 ? userId : null,
            AuditActions.LunchDishUpdate,
            nameof(Dish),
            entity.Id.ToString(),
            oldVal,
            new { entity.Name, entity.Category, entity.IsActive },
            null,
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ApiResponse<DishDto>.Ok(MapDishDto(entity), "Đã cập nhật thông tin món ăn.");
    }

    public async Task<ApiResponse<bool>> DeleteDishAsync(int dishId, int userId, CancellationToken cancellationToken = default)
    {
        var dishRepo = _unitOfWork.Repository<Dish>();
        var entity = await dishRepo.Query().FirstOrDefaultAsync(d => d.Id == dishId, cancellationToken);
        if (entity == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG11, new List<string> { "Không tìm thấy món ăn." });
        }

        var tplItemRepo = _unitOfWork.Repository<WeeklyMenuTemplateItem>();
        var dayDishRepo = _unitOfWork.Repository<LunchServiceDayDish>();

        var inTemplate = tplItemRepo != null && await tplItemRepo.Query().AnyAsync(i => i.DishId == dishId, cancellationToken);
        var inServiceDay = dayDishRepo != null && await dayDishRepo.Query().AnyAsync(s => s.DishId == dishId, cancellationToken);

        if (inTemplate || inServiceDay)
        {
            entity.IsActive = false;
            entity.UpdatedAt = DateTime.UtcNow;

            await _auditService.LogActionAsync(
                userId > 0 ? userId : null,
                AuditActions.LunchDishDelete,
                nameof(Dish),
                entity.Id.ToString(),
                new { IsActive = true },
                new { IsActive = false, Mode = "SoftDeactivate" },
                null,
                cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return ApiResponse<bool>.Ok(true, $"Món \"{entity.Name}\" đang được sử dụng trong thực đơn nên đã được chuyển sang trạng thái Ngưng dùng.");
        }

        await dishRepo.DeleteAsync(entity, cancellationToken);
        await _auditService.LogActionAsync(
            userId > 0 ? userId : null,
            AuditActions.LunchDishDelete,
            nameof(Dish),
            dishId.ToString(),
            new { entity.Name },
            new { Mode = "HardDelete" },
            null,
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ApiResponse<bool>.Ok(true, $"Đã xóa món \"{entity.Name}\" khỏi thư viện.");
    }

    // ==================== 2. MẪU THỰC ĐƠN TUẦN ====================

    public async Task<ApiResponse<List<WeeklyMenuTemplateDto>>> GetTemplatesAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var tplRepo = _unitOfWork.Repository<WeeklyMenuTemplate>();
        if (tplRepo == null) return ApiResponse<List<WeeklyMenuTemplateDto>>.Ok(new List<WeeklyMenuTemplateDto>());

        var query = tplRepo.Query()
            .Include(t => t.Items)
                .ThenInclude(i => i.Dish)
            .AsQueryable();

        if (!includeInactive)
        {
            query = query.Where(t => t.IsActive);
        }

        var templates = await query.OrderBy(t => t.Name).ToListAsync(cancellationToken);
        return ApiResponse<List<WeeklyMenuTemplateDto>>.Ok(templates.Select(MapTemplateDto).ToList());
    }

    private static WeeklyMenuTemplateDto MapTemplateDto(WeeklyMenuTemplate t) => new()
    {
        Id = t.Id,
        Name = t.Name,
        Description = t.Description,
        IsActive = t.IsActive,
        UpdatedAt = UtcDateTimeHelper.Normalize(t.UpdatedAt),
        Items = t.Items
            .Where(i => i.Dish != null)
            .OrderBy(i => i.DayOfWeek)
            .ThenBy(i => i.SortOrder)
            .ThenBy(i => i.Id)
            .Select(i => new WeeklyMenuTemplateItemDto
            {
                DayOfWeek = i.DayOfWeek,
                DishId = i.DishId,
                DishName = i.Dish.Name,
                Category = i.Dish.Category,
                SortOrder = i.SortOrder
            })
            .ToList()
    };

    private async Task<(bool Ok, string? ErrorMessage, List<WeeklyMenuTemplateItem> Items)> ValidateAndBuildTemplateItemsAsync(
        List<WeeklyMenuTemplateItemInputDto>? inputs,
        CancellationToken cancellationToken)
    {
        if (inputs == null || inputs.Count == 0)
        {
            return (false, "Thực đơn tuần phải có ít nhất một món ăn.", new List<WeeklyMenuTemplateItem>());
        }

        var invalidDay = inputs.Any(i => i.DayOfWeek < 1 || i.DayOfWeek > 6);
        if (invalidDay)
        {
            return (false, "Thứ trong thực đơn tuần chỉ nhận giá trị từ 1 (Thứ 2) đến 6 (Thứ 7).", new List<WeeklyMenuTemplateItem>());
        }

        var dishIds = inputs.Select(i => i.DishId).Distinct().ToList();
        var dishRepo = _unitOfWork.Repository<Dish>();
        var validDishIds = (await dishRepo.Query()
            .Where(d => dishIds.Contains(d.Id))
            .Select(d => d.Id)
            .ToListAsync(cancellationToken)).ToHashSet();

        if (validDishIds.Count != dishIds.Count)
        {
            return (false, "Một hoặc nhiều món ăn trong thực đơn tuần không tồn tại.", new List<WeeklyMenuTemplateItem>());
        }

        var deduped = inputs
            .GroupBy(i => new { i.DayOfWeek, i.DishId })
            .Select((g, idx) => new WeeklyMenuTemplateItem
            {
                DayOfWeek = g.Key.DayOfWeek,
                DishId = g.Key.DishId,
                SortOrder = g.First().SortOrder > 0 ? g.First().SortOrder : idx + 1
            })
            .ToList();

        return (true, null, deduped);
    }

    public async Task<ApiResponse<WeeklyMenuTemplateDto>> CreateTemplateAsync(int userId, UpsertWeeklyMenuTemplateRequestDto request, CancellationToken cancellationToken = default)
    {
        var name = (request.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120)
        {
            return ApiResponse<WeeklyMenuTemplateDto>.Fail(SystemMessages.MSG01, new List<string> { "Tên thực đơn tuần không được để trống và tối đa 120 ký tự." });
        }

        var desc = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (desc != null && desc.Length > 250)
        {
            return ApiResponse<WeeklyMenuTemplateDto>.Fail(SystemMessages.MSG01, new List<string> { "Mô tả thực đơn tuần tối đa 250 ký tự." });
        }

        var tplRepo = _unitOfWork.Repository<WeeklyMenuTemplate>();
        if (await tplRepo.Query().AnyAsync(t => t.Name.ToLower() == name.ToLower(), cancellationToken))
        {
            return ApiResponse<WeeklyMenuTemplateDto>.Fail(SystemMessages.MSG09, new List<string> { $"Thực đơn tuần \"{name}\" đã tồn tại." });
        }

        var (ok, err, builtItems) = await ValidateAndBuildTemplateItemsAsync(request.Items, cancellationToken);
        if (!ok)
        {
            return ApiResponse<WeeklyMenuTemplateDto>.Fail(SystemMessages.MSG01, new List<string> { err! });
        }

        var now = DateTime.UtcNow;
        var entity = new WeeklyMenuTemplate
        {
            Name = name,
            Description = desc,
            IsActive = request.IsActive,
            CreatedByUserId = userId > 0 ? userId : null,
            CreatedAt = now,
            UpdatedAt = now,
            Items = builtItems
        };

        await tplRepo.AddAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _auditService.LogActionAsync(
            userId > 0 ? userId : null,
            AuditActions.LunchMenuTemplateCreate,
            nameof(WeeklyMenuTemplate),
            entity.Id.ToString(),
            null,
            new { entity.Name, ItemCount = builtItems.Count },
            null,
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var loaded = await tplRepo.Query()
            .Include(t => t.Items).ThenInclude(i => i.Dish)
            .FirstAsync(t => t.Id == entity.Id, cancellationToken);
        return ApiResponse<WeeklyMenuTemplateDto>.Ok(MapTemplateDto(loaded), "Đã tạo thực đơn tuần thành công.");
    }

    public async Task<ApiResponse<WeeklyMenuTemplateDto>> UpdateTemplateAsync(int templateId, int userId, UpsertWeeklyMenuTemplateRequestDto request, CancellationToken cancellationToken = default)
    {
        var name = (request.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120)
        {
            return ApiResponse<WeeklyMenuTemplateDto>.Fail(SystemMessages.MSG01, new List<string> { "Tên thực đơn tuần không được để trống và tối đa 120 ký tự." });
        }

        var desc = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (desc != null && desc.Length > 250)
        {
            return ApiResponse<WeeklyMenuTemplateDto>.Fail(SystemMessages.MSG01, new List<string> { "Mô tả thực đơn tuần tối đa 250 ký tự." });
        }

        var tplRepo = _unitOfWork.Repository<WeeklyMenuTemplate>();
        var entity = await tplRepo.Query()
            .Include(t => t.Items)
            .FirstOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (entity == null)
        {
            return ApiResponse<WeeklyMenuTemplateDto>.Fail(SystemMessages.MSG11, new List<string> { "Không tìm thấy thực đơn tuần." });
        }

        if (await tplRepo.Query().AnyAsync(t => t.Id != templateId && t.Name.ToLower() == name.ToLower(), cancellationToken))
        {
            return ApiResponse<WeeklyMenuTemplateDto>.Fail(SystemMessages.MSG09, new List<string> { $"Thực đơn tuần \"{name}\" đã tồn tại." });
        }

        var (ok, err, builtItems) = await ValidateAndBuildTemplateItemsAsync(request.Items, cancellationToken);
        if (!ok)
        {
            return ApiResponse<WeeklyMenuTemplateDto>.Fail(SystemMessages.MSG01, new List<string> { err! });
        }

        var oldSummary = new { entity.Name, entity.Description, entity.IsActive, ItemCount = entity.Items.Count };

        var itemRepo = _unitOfWork.Repository<WeeklyMenuTemplateItem>();
        foreach (var oldItem in entity.Items.ToList())
        {
            if (itemRepo != null)
            {
                await itemRepo.DeleteAsync(oldItem, cancellationToken);
            }
            entity.Items.Remove(oldItem);
        }

        entity.Name = name;
        entity.Description = desc;
        entity.IsActive = request.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;

        foreach (var newItem in builtItems)
        {
            newItem.TemplateId = entity.Id;
            entity.Items.Add(newItem);
        }

        await _auditService.LogActionAsync(
            userId > 0 ? userId : null,
            AuditActions.LunchMenuTemplateUpdate,
            nameof(WeeklyMenuTemplate),
            entity.Id.ToString(),
            oldSummary,
            new { entity.Name, entity.Description, entity.IsActive, ItemCount = builtItems.Count },
            null,
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var loaded = await tplRepo.Query()
            .Include(t => t.Items).ThenInclude(i => i.Dish)
            .FirstAsync(t => t.Id == entity.Id, cancellationToken);
        return ApiResponse<WeeklyMenuTemplateDto>.Ok(MapTemplateDto(loaded), "Đã cập nhật thực đơn tuần.");
    }

    public async Task<ApiResponse<bool>> DeleteTemplateAsync(int templateId, int userId, CancellationToken cancellationToken = default)
    {
        var tplRepo = _unitOfWork.Repository<WeeklyMenuTemplate>();
        var entity = await tplRepo.Query().FirstOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (entity == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG11, new List<string> { "Không tìm thấy thực đơn tuần." });
        }

        await tplRepo.DeleteAsync(entity, cancellationToken);
        await _auditService.LogActionAsync(
            userId > 0 ? userId : null,
            AuditActions.LunchMenuTemplateDelete,
            nameof(WeeklyMenuTemplate),
            templateId.ToString(),
            new { entity.Name },
            null,
            null,
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ApiResponse<bool>.Ok(true, $"Đã xóa thực đơn tuần \"{entity.Name}\".");
    }

    public async Task<ApiResponse<ApplyMenuTemplateResultDto>> ApplyTemplateAsync(
        int templateId,
        int userId,
        ApplyMenuTemplateRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var start = request.FromDate.Date;
        var end = request.ToDate.Date;
        if (end < start || (end - start).TotalDays > 62)
        {
            return ApiResponse<ApplyMenuTemplateResultDto>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Khoảng ngày áp dụng thực đơn tuần không hợp lệ (tối đa 62 ngày)." });
        }

        TimeSpan? customCutoff = null;
        if (!string.IsNullOrWhiteSpace(request.CutoffTime))
        {
            if (!TimeSpan.TryParse(request.CutoffTime, out var parsedCutoff) || parsedCutoff < MinCutoffTime || parsedCutoff > MaxCutoffTime)
            {
                return ApiResponse<ApplyMenuTemplateResultDto>.Fail(
                    SystemMessages.MSG01,
                    new List<string> { "Giờ chốt suất ăn (CutoffTime) phải trong khoảng 06:00 đến 11:00." });
            }
            customCutoff = parsedCutoff;
        }

        var tplRepo = _unitOfWork.Repository<WeeklyMenuTemplate>();
        var template = await tplRepo.Query()
            .Include(t => t.Items)
                .ThenInclude(i => i.Dish)
            .FirstOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template == null || !template.IsActive)
        {
            return ApiResponse<ApplyMenuTemplateResultDto>.Fail(SystemMessages.MSG11, new List<string> { "Không tìm thấy thực đơn tuần đang hoạt động." });
        }

        var calRepo = _unitOfWork.Repository<SchoolCalendarDay>();
        var calendarMap = calRepo == null
            ? new Dictionary<DateTime, bool>()
            : (await calRepo.Query()
                .Where(d => d.Date >= start && d.Date <= end)
                .ToListAsync(cancellationToken))
                .GroupBy(d => d.Date.Date)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First().IsSchoolDay);

        var serviceDayRepo = _unitOfWork.Repository<LunchServiceDay>();
        var existingDays = await serviceDayRepo.Query()
            .Include(d => d.Dishes)
            .Where(d => d.Date >= start && d.Date <= end)
            .ToDictionaryAsync(d => d.Date.Date, cancellationToken);

        var dayDishRepo = _unitOfWork.Repository<LunchServiceDayDish>();
        var result = new ApplyMenuTemplateResultDto();

        for (var cur = start; cur <= end; cur = cur.AddDays(1))
        {
            if (!SchoolCalendarHelper.IsSchoolDay(cur, calendarMap))
            {
                result.SkippedNonSchoolDates.Add(cur);
                continue;
            }

            existingDays.TryGetValue(cur, out var sDay);
            if (sDay != null && (sDay.IsLocked || !sDay.IsServing))
            {
                result.SkippedLockedDates.Add(cur);
                continue;
            }

            if (sDay != null && sDay.Dishes.Count > 0 && !request.OverwriteExistingMenus)
            {
                result.SkippedExistingDates.Add(cur);
                continue;
            }

            var dow = cur.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)cur.DayOfWeek;
            var templateItems = template.Items
                .Where(i => i.DayOfWeek == dow && i.Dish != null && i.Dish.IsActive)
                .ToList();
            if (templateItems.Count == 0 && dow == 6)
            {
                // Nếu thứ 7 học bù chưa định nghĩa riêng trong mẫu thì mượn thực đơn Thứ 2 của mẫu
                templateItems = template.Items
                    .Where(i => i.DayOfWeek == 1 && i.Dish != null && i.Dish.IsActive)
                    .ToList();
            }

            if (templateItems.Count == 0)
            {
                result.SkippedNonSchoolDates.Add(cur);
                continue;
            }

            if (sDay == null)
            {
                sDay = new LunchServiceDay
                {
                    Date = cur,
                    IsServing = true,
                    CutoffTime = customCutoff ?? _options.LunchCutoff,
                    IsLocked = false
                };
                await serviceDayRepo.AddAsync(sDay, cancellationToken);
                existingDays[cur] = sDay;
            }
            else if (customCutoff.HasValue)
            {
                sDay.CutoffTime = customCutoff.Value;
            }

            // Remove the day's old dishes before applying the template's dishes
            foreach (var oldDish in sDay.Dishes.ToList())
            {
                if (dayDishRepo != null)
                {
                    await dayDishRepo.DeleteAsync(oldDish, cancellationToken);
                }
                sDay.Dishes.Remove(oldDish);
            }

            var appliedDayDishes = new List<LunchServiceDayDish>();
            foreach (var item in templateItems)
            {
                var newDayDish = new LunchServiceDayDish
                {
                    LunchServiceDayId = sDay.Id,
                    LunchServiceDay = sDay,
                    DishId = item.DishId,
                    Dish = item.Dish,
                    SortOrder = item.SortOrder
                };
                sDay.Dishes.Add(newDayDish);
                appliedDayDishes.Add(newDayDish);
            }

            var appliedDishes = BuildDayDishes(appliedDayDishes);
            sDay.Remarks = BuildSummaryRemarks(appliedDishes);
            result.AppliedDates.Add(cur);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _auditService.LogActionAsync(
            userId > 0 ? userId : null,
            AuditActions.LunchMenuTemplateApply,
            nameof(WeeklyMenuTemplate),
            template.Id.ToString(),
            null,
            new
            {
                TemplateName = template.Name,
                FromDate = start.ToString("yyyy-MM-dd"),
                ToDate = end.ToString("yyyy-MM-dd"),
                AppliedCount = result.AppliedDates.Count,
                SkippedLockedCount = result.SkippedLockedDates.Count
            },
            null,
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ApiResponse<ApplyMenuTemplateResultDto>.Ok(
            result,
            $"Đã áp dụng \"{template.Name}\" cho {result.AppliedDates.Count} ngày học.");
    }
}

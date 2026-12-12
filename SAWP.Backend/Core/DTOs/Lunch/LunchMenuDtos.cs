using Core.Enums;

namespace Core.DTOs;

public class DishDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DishCategory Category { get; set; }
    public bool IsActive { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class DishSummaryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DishCategory Category { get; set; }
}

public class UpsertDishRequestDto
{
    public string Name { get; set; } = string.Empty;
    public DishCategory Category { get; set; } = DishCategory.MainDish;
    public bool IsActive { get; set; } = true;
}

public class BatchCreateDishesRequestDto
{
    public DishCategory Category { get; set; } = DishCategory.MainDish;
    public bool IsActive { get; set; } = true;
    public List<string> Names { get; set; } = new();
}

public class BatchCreateDishesResultDto
{
    public List<DishDto> CreatedDishes { get; set; } = new();
    public List<string> SkippedExistingNames { get; set; } = new();
}

public class WeeklyMenuTemplateItemDto
{
    public int DayOfWeek { get; set; }
    public int DishId { get; set; }
    public string DishName { get; set; } = string.Empty;
    public DishCategory Category { get; set; }
    public int SortOrder { get; set; }
}

public class WeeklyMenuTemplateDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<WeeklyMenuTemplateItemDto> Items { get; set; } = new();
}

public class WeeklyMenuTemplateItemInputDto
{
    public int DayOfWeek { get; set; }
    public int DishId { get; set; }
    public int SortOrder { get; set; }
}

public class UpsertWeeklyMenuTemplateRequestDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public List<WeeklyMenuTemplateItemInputDto> Items { get; set; } = new();
}

public class ApplyMenuTemplateRequestDto
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public string? CutoffTime { get; set; }
    public bool OverwriteExistingMenus { get; set; } = true;
}

public class ApplyMenuTemplateResultDto
{
    public List<DateTime> AppliedDates { get; set; } = new();
    public List<DateTime> SkippedLockedDates { get; set; } = new();
    public List<DateTime> SkippedNonSchoolDates { get; set; } = new();
    public List<DateTime> SkippedExistingDates { get; set; } = new();
}

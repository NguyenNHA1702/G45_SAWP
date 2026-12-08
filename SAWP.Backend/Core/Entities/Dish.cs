using Core.Enums;

namespace Core.Entities;

public class Dish
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DishCategory Category { get; set; } = DishCategory.MainDish;

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<WeeklyMenuTemplateItem> TemplateItems { get; set; } = new List<WeeklyMenuTemplateItem>();
    public virtual ICollection<LunchServiceDayDish> ServiceDayDishes { get; set; } = new List<LunchServiceDayDish>();
}

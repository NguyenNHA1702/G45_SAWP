using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Configuration;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using Core.Interfaces;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Services.Implementations;
using Xunit;

namespace SAWP.UnitTests;

public class LunchMenuServiceTests : TestBase
{
    private readonly Mock<ISchoolClock> _clockMock;
    private readonly LunchMenuService _menuService;
    private readonly LunchService _lunchService;

    public LunchMenuServiceTests()
    {
        _clockMock = new Mock<ISchoolClock>();
        _clockMock.Setup(c => c.Today).Returns(new DateTime(2026, 11, 2)); // Thứ 2
        _clockMock.Setup(c => c.Now).Returns(new DateTime(2026, 11, 2, 7, 30, 0));
        _clockMock.Setup(c => c.ToSchoolTime(It.IsAny<DateTime>())).Returns((DateTime dt) => dt);

        var options = Options.Create(new SchoolOptions { LunchCutoffTime = "08:15" });
        _menuService = new LunchMenuService(UnitOfWorkMock.Object, _clockMock.Object, options, AuditServiceMock.Object);
        _lunchService = new LunchService(UnitOfWorkMock.Object, _clockMock.Object, options, AuditServiceMock.Object);
    }

    [Fact]
    public async Task CreateDish_DuplicateName_ReturnsFail()
    {
        SetupRepository(new List<Dish>
        {
            new() { Id = 1, Name = "Cá basa sốt cà chua", Category = DishCategory.MainDish, IsActive = true }
        });

        var result = await _menuService.CreateDishAsync(10, new UpsertDishRequestDto
        {
            Name = "cá basa sốt cà chua",
            Category = DishCategory.MainDish
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    [Fact]
    public async Task DeleteDish_WhenUsedInServiceDay_SoftDeactivatesInsteadOfHardDelete()
    {
        var dishes = new List<Dish>
        {
            new() { Id = 5, Name = "Canh bí đỏ nấu tôm", Category = DishCategory.Soup, IsActive = true }
        };
        var dishRepo = SetupRepository(dishes);
        SetupRepository(new List<WeeklyMenuTemplateItem>());
        SetupRepository(new List<LunchServiceDayDish>
        {
            new() { Id = 1, LunchServiceDayId = 1, DishId = 5 }
        });

        var result = await _menuService.DeleteDishAsync(5, 10);

        result.Success.Should().BeTrue();
        dishes[0].IsActive.Should().BeFalse();
        dishRepo.Verify(r => r.DeleteAsync(It.IsAny<Dish>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteDish_WhenUnused_HardDeletes()
    {
        var dishes = new List<Dish>
        {
            new() { Id = 6, Name = "Món mới thử nghiệm", Category = DishCategory.MainDish, IsActive = true }
        };
        var dishRepo = SetupRepository(dishes);
        SetupRepository(new List<WeeklyMenuTemplateItem>());
        SetupRepository(new List<LunchServiceDayDish>());

        var result = await _menuService.DeleteDishAsync(6, 10);

        result.Success.Should().BeTrue();
        dishRepo.Verify(r => r.DeleteAsync(It.Is<Dish>(d => d.Id == 6), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApplyTemplate_RespectsSchoolCalendarMakeupSaturdayAndSkipsLockedOrHoliday()
    {
        // Thứ 2 (2026-11-02) -> Thứ 7 (2026-11-07)
        // Thứ 3 (2026-11-03) là ngày đã khóa (IsLocked = true)
        // Thứ 4 (2026-11-04) nghỉ lễ theo SchoolCalendarDay (IsSchoolDay = false)
        // Thứ 7 (2026-11-07) học bù theo SchoolCalendarDay (IsSchoolDay = true)
        var dish1 = new Dish { Id = 1, Name = "Cơm trắng dẻo", Category = DishCategory.Starch, IsActive = true };
        var dish2 = new Dish { Id = 2, Name = "Gà kho nấm", Category = DishCategory.MainDish, IsActive = true };

        var template = new WeeklyMenuTemplate
        {
            Id = 10,
            Name = "Mẫu Tuần Chuẩn",
            IsActive = true,
            Items = new List<WeeklyMenuTemplateItem>
            {
                new() { Id = 1, TemplateId = 10, DayOfWeek = 1, DishId = 1, Dish = dish1, SortOrder = 1 },
                new() { Id = 2, TemplateId = 10, DayOfWeek = 1, DishId = 2, Dish = dish2, SortOrder = 2 },
                new() { Id = 3, TemplateId = 10, DayOfWeek = 2, DishId = 1, Dish = dish1, SortOrder = 1 },
                new() { Id = 4, TemplateId = 10, DayOfWeek = 4, DishId = 1, Dish = dish1, SortOrder = 1 },
                new() { Id = 5, TemplateId = 10, DayOfWeek = 5, DishId = 1, Dish = dish1, SortOrder = 1 },
            }
        };

        SetupRepository(new List<WeeklyMenuTemplate> { template });
        SetupRepository(new List<SchoolCalendarDay>
        {
            new() { Id = 1, Date = new DateTime(2026, 11, 4), IsSchoolDay = false, Note = "Nghỉ lễ trường" },
            new() { Id = 2, Date = new DateTime(2026, 11, 7), IsSchoolDay = true, Note = "Học bù T7" }
        });

        var lockedTuesday = new LunchServiceDay
        {
            Id = 100,
            Date = new DateTime(2026, 11, 3),
            IsServing = true,
            IsLocked = true,
            Remarks = "Đã chốt trước"
        };
        var serviceDays = new List<LunchServiceDay> { lockedTuesday };
        SetupRepository(serviceDays);
        SetupRepository(new List<LunchServiceDayDish>());

        var result = await _menuService.ApplyTemplateAsync(10, 99, new ApplyMenuTemplateRequestDto
        {
            FromDate = new DateTime(2026, 11, 2),
            ToDate = new DateTime(2026, 11, 7),
            CutoffTime = "08:15",
            OverwriteExistingMenus = true
        });

        result.Success.Should().BeTrue();
        result.Data!.AppliedDates.Should().Contain(new[]
        {
            new DateTime(2026, 11, 2),
            new DateTime(2026, 11, 5),
            new DateTime(2026, 11, 6),
            new DateTime(2026, 11, 7), // Thứ 7 học bù mượn thực đơn Thứ 2 của mẫu
        });
        result.Data.SkippedLockedDates.Should().Contain(new DateTime(2026, 11, 3));
        result.Data.SkippedNonSchoolDates.Should().Contain(new DateTime(2026, 11, 4));
        lockedTuesday.Remarks.Should().Be("Đã chốt trước");

        var mondayServiceDay = serviceDays.First(d => d.Date == new DateTime(2026, 11, 2));
        mondayServiceDay.Remarks.Should().Be("Cơm trắng dẻo, Gà kho nấm");
    }

    [Fact]
    public async Task UpsertServiceDays_WithMenuTemplateId_AppliesTheOneMenuOfTheMatchingWeekday()
    {
        var thursday = new DateTime(2026, 11, 26); // Thursday => DayOfWeek = 4
        var mainDish = new Dish { Id = 1, Name = "Trứng đúc thịt hấp", Category = DishCategory.MainDish, IsActive = true };
        var soupDish = new Dish { Id = 2, Name = "Canh rau ngót", Category = DishCategory.Soup, IsActive = true };
        var fridayDish = new Dish { Id = 3, Name = "Cá basa sốt cà chua", Category = DishCategory.MainDish, IsActive = true };

        var template = new WeeklyMenuTemplate
        {
            Id = 20,
            Name = "Thực đơn Tuần A",
            IsActive = true,
            Items = new List<WeeklyMenuTemplateItem>
            {
                new() { Id = 1, TemplateId = 20, DayOfWeek = 4, DishId = 1, Dish = mainDish, SortOrder = 1 },
                new() { Id = 2, TemplateId = 20, DayOfWeek = 4, DishId = 2, Dish = soupDish, SortOrder = 2 },
                new() { Id = 3, TemplateId = 20, DayOfWeek = 5, DishId = 3, Dish = fridayDish, SortOrder = 1 },
            }
        };

        SetupRepository(new List<WeeklyMenuTemplate> { template });
        SetupRepository(new List<LunchServiceDay>());
        SetupRepository(new List<LunchServiceDayDish>());

        var res = await _lunchService.UpsertServiceDaysAsync(99, new UpsertLunchServiceDaysRequestDto
        {
            Dates = new List<DateTime> { thursday },
            IsServing = true,
            CutoffTime = "08:15",
            MenuTemplateId = 20
        });

        res.Success.Should().BeTrue();
        res.Data.Should().ContainSingle();
        res.Data![0].Remarks.Should().Be("Trứng đúc thịt hấp, Canh rau ngót");
        var dishNames = res.Data[0].Dishes.Select(d => d.Name).ToList();
        dishNames.Should().Equal("Trứng đúc thịt hấp", "Canh rau ngót");
    }

    [Fact]
    public async Task UpsertServiceDays_ChangeCutoffWithoutTemplate_PreservesExistingDishesAndRemarks()
    {
        var thursday = new DateTime(2026, 11, 26);
        var stdDish = new Dish { Id = 1, Name = "Cá basa sốt cà chua", Category = DishCategory.MainDish, IsActive = true };
        var existingDay = new LunchServiceDay
        {
            Id = 55,
            Date = thursday,
            IsServing = true,
            CutoffTime = new TimeSpan(8, 15, 0),
            Remarks = "Cá basa sốt cà chua",
            Dishes = new List<LunchServiceDayDish>
            {
                new() { Id = 1, LunchServiceDayId = 55, DishId = 1, Dish = stdDish, SortOrder = 1 }
            }
        };

        SetupRepository(new List<LunchServiceDay> { existingDay });
        SetupRepository(new List<LunchServiceDayDish>());

        var res = await _lunchService.UpsertServiceDaysAsync(99, new UpsertLunchServiceDaysRequestDto
        {
            Dates = new List<DateTime> { thursday },
            IsServing = true,
            CutoffTime = "08:30"
        });

        res.Success.Should().BeTrue();
        res.Data![0].CutoffTime.Should().Be("08:30");
        res.Data[0].Remarks.Should().Be("Cá basa sốt cà chua");
        res.Data[0].Dishes.Should().ContainSingle(d => d.Name == "Cá basa sốt cà chua");
    }

    // ==================== 1. GetDishesAsync (N/A/B) ====================

    [Fact]
    public async Task GetDishes_DefaultExcludesInactive_ReturnsSortedActiveDishes()
    {
        SetupRepository(new List<Dish>
        {
            new() { Id = 1, Name = "Thịt kho", Category = DishCategory.MainDish, IsActive = true },
            new() { Id = 2, Name = "Canh bí", Category = DishCategory.Soup, IsActive = true },
            new() { Id = 3, Name = "Món cũ", Category = DishCategory.MainDish, IsActive = false }
        });

        var res = await _menuService.GetDishesAsync();

        res.Success.Should().BeTrue();
        res.Data.Should().HaveCount(2);
        res.Data!.Should().NotContain(d => !d.IsActive);
        res.Data[0].Name.Should().Be("Thịt kho");
        res.Data[1].Name.Should().Be("Canh bí");
    }

    [Fact]
    public async Task GetDishes_IncludeInactiveAndFiltersByCategoryAndSearch_ReturnsMatches()
    {
        SetupRepository(new List<Dish>
        {
            new() { Id = 1, Name = "Đậu phụ sốt cà", Category = DishCategory.MainDish, IsActive = false },
            new() { Id = 2, Name = "Gà kho gừng", Category = DishCategory.MainDish, IsActive = true },
            new() { Id = 3, Name = "Canh rau ngót", Category = DishCategory.Soup, IsActive = true }
        });

        var res = await _menuService.GetDishesAsync(DishCategory.MainDish, "  đậu phụ ", includeInactive: true);

        res.Success.Should().BeTrue();
        res.Data.Should().ContainSingle(d => d.Id == 1);
    }

    [Fact]
    public async Task GetDishes_NoMatchingSearch_ReturnsEmptyList()
    {
        SetupRepository(new List<Dish>
        {
            new() { Id = 1, Name = "Cơm trắng", Category = DishCategory.Starch, IsActive = true }
        });

        var res = await _menuService.GetDishesAsync(search: "pizza");

        res.Success.Should().BeTrue();
        res.Data.Should().BeEmpty();
    }

    // ==================== 2. CreateDishAsync (N/A/B) ====================

    [Fact]
    public async Task CreateDish_ValidInput_CreatesDishAndLogsAudit()
    {
        var dishes = new List<Dish>();
        SetupRepository(dishes);

        var res = await _menuService.CreateDishAsync(10, new UpsertDishRequestDto
        {
            Name = "  Cá hồi áp chảo  ",
            Category = DishCategory.MainDish,
            IsActive = true
        });

        res.Success.Should().BeTrue();
        res.Data!.Name.Should().Be("Cá hồi áp chảo");
        dishes.Should().ContainSingle();
        AuditServiceMock.Verify(a => a.LogActionAsync(10, AuditActions.LunchDishCreate, nameof(Dish), It.IsAny<string>(), null, It.IsAny<object?>(), null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateDish_EmptyOrTooLongName_FailsWithMSG01()
    {
        SetupRepository(new List<Dish>());

        var emptyRes = await _menuService.CreateDishAsync(10, new UpsertDishRequestDto { Name = "   " });
        var longRes = await _menuService.CreateDishAsync(10, new UpsertDishRequestDto { Name = new string('A', 121) });

        emptyRes.Success.Should().BeFalse();
        emptyRes.Code.Should().Be(SystemMessages.MSG01.Code);
        longRes.Success.Should().BeFalse();
        longRes.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task CreateDish_Exact120CharName_Succeeds()
    {
        SetupRepository(new List<Dish>());

        var res = await _menuService.CreateDishAsync(10, new UpsertDishRequestDto
        {
            Name = new string('M', 120),
            Category = DishCategory.SideDish
        });

        res.Success.Should().BeTrue();
        res.Data!.Name.Should().HaveLength(120);
    }

    [Fact]
    public async Task CreateDishesBatch_ValidMixedInput_CreatesNewAndSkipsExistingAndDuplicatesIncludingNfd()
    {
        var dishes = new List<Dish>
        {
            new() { Id = 1, Name = "Canh bí đỏ nấu tôm tươi", Category = DishCategory.Soup, IsActive = true }
        };
        SetupRepository(dishes);

        var decomposedExisting = "canh bí đỏ nấu tôm tươi".Normalize(System.Text.NormalizationForm.FormD);
        var res = await _menuService.CreateDishesBatchAsync(25, new BatchCreateDishesRequestDto
        {
            Category = DishCategory.Soup,
            IsActive = true,
            Names = new List<string>
            {
                "  Canh rau dền thịt băm  ",
                "   ",
                decomposedExisting,
                "Canh chua cá lóc",
                "canh rau dền thịt băm"
            }
        });

        res.Success.Should().BeTrue();
        res.Data!.CreatedDishes.Should().HaveCount(2);
        res.Data.CreatedDishes.Select(d => d.Name).Should().Equal("Canh rau dền thịt băm", "Canh chua cá lóc");
        res.Data.SkippedExistingNames.Should().HaveCount(2);
        dishes.Should().HaveCount(3);
        AuditServiceMock.Verify(
            a => a.LogActionAsync(25, AuditActions.LunchDishCreate, nameof(Dish), It.IsAny<string>(), null, It.IsAny<object?>(), null, It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task CreateDishesBatch_AllExisting_ReturnsSuccessWithZeroCreatedAndNoAudit()
    {
        SetupRepository(new List<Dish>
        {
            new() { Id = 1, Name = "Cơm trắng dẻo", Category = DishCategory.Starch, IsActive = true }
        });

        var res = await _menuService.CreateDishesBatchAsync(25, new BatchCreateDishesRequestDto
        {
            Category = DishCategory.Starch,
            Names = new List<string> { "cơm trắng dẻo", "Cơm trắng dẻo" }
        });

        res.Success.Should().BeTrue();
        res.Data!.CreatedDishes.Should().BeEmpty();
        res.Data.SkippedExistingNames.Should().ContainSingle();
        AuditServiceMock.Verify(
            a => a.LogActionAsync(It.IsAny<int?>(), AuditActions.LunchDishCreate, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<object?>(), It.IsAny<object?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateDishesBatch_EmptyOrTooLongOrHtmlOrInvalidCategory_FailsWithMSG01()
    {
        SetupRepository(new List<Dish>());

        var emptyRes = await _menuService.CreateDishesBatchAsync(10, new BatchCreateDishesRequestDto
        {
            Category = DishCategory.MainDish,
            Names = new List<string> { "  ", "" }
        });
        var longRes = await _menuService.CreateDishesBatchAsync(10, new BatchCreateDishesRequestDto
        {
            Category = DishCategory.MainDish,
            Names = new List<string> { "Món hợp lệ", new string('A', 121) }
        });
        var htmlRes = await _menuService.CreateDishesBatchAsync(10, new BatchCreateDishesRequestDto
        {
            Category = DishCategory.MainDish,
            Names = new List<string> { "<script>alert(1)</script>" }
        });
        var overLimitRes = await _menuService.CreateDishesBatchAsync(10, new BatchCreateDishesRequestDto
        {
            Category = DishCategory.MainDish,
            Names = Enumerable.Range(1, 101).Select(i => $"Món {i}").ToList()
        });
        var badCatRes = await _menuService.CreateDishesBatchAsync(10, new BatchCreateDishesRequestDto
        {
            Category = (DishCategory)99,
            Names = new List<string> { "Món hợp lệ" }
        });

        emptyRes.Code.Should().Be(SystemMessages.MSG01.Code);
        longRes.Code.Should().Be(SystemMessages.MSG01.Code);
        htmlRes.Code.Should().Be(SystemMessages.MSG01.Code);
        overLimitRes.Code.Should().Be(SystemMessages.MSG01.Code);
        badCatRes.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    // ==================== 3. UpdateDishAsync (N/A/B) ====================

    [Fact]
    public async Task UpdateDish_ValidInput_UpdatesFieldsAndLogsAudit()
    {
        var dish = new Dish { Id = 1, Name = "Cơm trắng", Category = DishCategory.Starch, IsActive = true };
        SetupRepository(new List<Dish> { dish });

        var res = await _menuService.UpdateDishAsync(1, 10, new UpsertDishRequestDto
        {
            Name = "Cơm gạo lứt",
            Category = DishCategory.Starch,
            IsActive = true
        });

        res.Success.Should().BeTrue();
        res.Data!.Name.Should().Be("Cơm gạo lứt");
        AuditServiceMock.Verify(a => a.LogActionAsync(10, AuditActions.LunchDishUpdate, nameof(Dish), "1", It.IsAny<object?>(), It.IsAny<object?>(), null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateDish_SameNameOnSameDish_Succeeds()
    {
        SetupRepository(new List<Dish> { new() { Id = 1, Name = "Cơm trắng", Category = DishCategory.Starch, IsActive = true } });

        var res = await _menuService.UpdateDishAsync(1, 10, new UpsertDishRequestDto { Name = "cơm trắng", Category = DishCategory.Starch, IsActive = false });

        res.Success.Should().BeTrue();
        res.Data!.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateDish_NotFound_FailsWithMSG11()
    {
        SetupRepository(new List<Dish>());

        var res = await _menuService.UpdateDishAsync(999, 10, new UpsertDishRequestDto { Name = "Món mới" });

        res.Success.Should().BeFalse();
        res.Code.Should().Be(SystemMessages.MSG11.Code);
    }

    [Fact]
    public async Task UpdateDish_DuplicateNameAnotherDish_FailsWithMSG09()
    {
        SetupRepository(new List<Dish>
        {
            new() { Id = 1, Name = "Món A", IsActive = true },
            new() { Id = 2, Name = "Món B", IsActive = true }
        });

        var res = await _menuService.UpdateDishAsync(1, 10, new UpsertDishRequestDto { Name = "món b" });

        res.Success.Should().BeFalse();
        res.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    [Fact]
    public async Task UpdateDish_InvalidName_FailsWithMSG01()
    {
        SetupRepository(new List<Dish> { new() { Id = 1, Name = "Món A", IsActive = true } });

        var emptyRes = await _menuService.UpdateDishAsync(1, 10, new UpsertDishRequestDto { Name = "" });
        var longRes = await _menuService.UpdateDishAsync(1, 10, new UpsertDishRequestDto { Name = new string('Z', 121) });

        emptyRes.Success.Should().BeFalse();
        emptyRes.Code.Should().Be(SystemMessages.MSG01.Code);
        longRes.Success.Should().BeFalse();
        longRes.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    // ==================== 4. DeleteDishAsync (additional N/A) ====================

    [Fact]
    public async Task DeleteDish_WhenUsedInTemplate_SoftDeactivatesInsteadOfHardDelete()
    {
        var dishes = new List<Dish> { new() { Id = 7, Name = "Trứng chiên", IsActive = true } };
        var dishRepo = SetupRepository(dishes);
        SetupRepository(new List<WeeklyMenuTemplateItem> { new() { Id = 1, TemplateId = 1, DishId = 7 } });
        SetupRepository(new List<LunchServiceDayDish>());

        var res = await _menuService.DeleteDishAsync(7, 10);

        res.Success.Should().BeTrue();
        dishes[0].IsActive.Should().BeFalse();
        dishRepo.Verify(r => r.DeleteAsync(It.IsAny<Dish>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteDish_NotFound_FailsWithMSG11()
    {
        SetupRepository(new List<Dish>());

        var res = await _menuService.DeleteDishAsync(999, 10);

        res.Success.Should().BeFalse();
        res.Code.Should().Be(SystemMessages.MSG11.Code);
    }

    // ==================== 5. GetTemplatesAsync (N/B) ====================

    [Fact]
    public async Task GetTemplates_DefaultExcludesInactive_ReturnsSortedItems()
    {
        var dish1 = new Dish { Id = 1, Name = "Cơm", Category = DishCategory.Starch };
        var dish2 = new Dish { Id = 2, Name = "Canh", Category = DishCategory.Soup };
        SetupRepository(new List<WeeklyMenuTemplate>
        {
            new()
            {
                Id = 1, Name = "Mẫu B", IsActive = true,
                Items = new List<WeeklyMenuTemplateItem>
                {
                    new() { Id = 2, DayOfWeek = 2, DishId = 2, Dish = dish2, SortOrder = 2 },
                    new() { Id = 1, DayOfWeek = 1, DishId = 1, Dish = dish1, SortOrder = 1 }
                }
            },
            new() { Id = 2, Name = "Mẫu A (Ẩn)", IsActive = false, Items = new List<WeeklyMenuTemplateItem>() }
        });

        var res = await _menuService.GetTemplatesAsync();

        res.Success.Should().BeTrue();
        res.Data.Should().ContainSingle(t => t.Id == 1);
        res.Data![0].Items[0].DayOfWeek.Should().Be(1);
        res.Data[0].Items[1].DayOfWeek.Should().Be(2);
    }

    [Fact]
    public async Task GetTemplates_IncludeInactive_ReturnsAllTemplates()
    {
        SetupRepository(new List<WeeklyMenuTemplate>
        {
            new() { Id = 1, Name = "Mẫu A", IsActive = true, Items = new List<WeeklyMenuTemplateItem>() },
            new() { Id = 2, Name = "Mẫu B", IsActive = false, Items = new List<WeeklyMenuTemplateItem>() }
        });

        var res = await _menuService.GetTemplatesAsync(includeInactive: true);

        res.Success.Should().BeTrue();
        res.Data.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetTemplates_EmptyRepository_ReturnsEmptyList()
    {
        SetupRepository(new List<WeeklyMenuTemplate>());

        var res = await _menuService.GetTemplatesAsync();

        res.Success.Should().BeTrue();
        res.Data.Should().BeEmpty();
    }

    // ==================== 6. CreateTemplateAsync (N/A/B) ====================

    [Fact]
    public async Task CreateTemplate_ValidInput_CreatesTemplateAndDeduplicatesItems()
    {
        var dish1 = new Dish { Id = 1, Name = "Cơm trắng", Category = DishCategory.Starch, IsActive = true };
        SetupRepository(new List<Dish> { dish1 });
        var templates = new List<WeeklyMenuTemplate>();
        SetupRepository(templates);

        var res = await _menuService.CreateTemplateAsync(10, new UpsertWeeklyMenuTemplateRequestDto
        {
            Name = "Thực đơn Tuần 1",
            Description = "Chuẩn tiểu học",
            IsActive = true,
            Items = new List<WeeklyMenuTemplateItemInputDto>
            {
                new() { DayOfWeek = 1, DishId = 1, SortOrder = 1 },
                new() { DayOfWeek = 1, DishId = 1, SortOrder = 2 },
                new() { DayOfWeek = 6, DishId = 1, SortOrder = 1 }
            }
        });

        res.Success.Should().BeTrue();
        templates.Should().ContainSingle();
        templates[0].Items.Should().HaveCount(2);
        AuditServiceMock.Verify(a => a.LogActionAsync(10, AuditActions.LunchMenuTemplateCreate, nameof(WeeklyMenuTemplate), It.IsAny<string>(), null, It.IsAny<object?>(), null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateTemplate_InvalidNameOrDescription_FailsWithMSG01()
    {
        SetupRepository(new List<WeeklyMenuTemplate>());

        var emptyName = await _menuService.CreateTemplateAsync(10, new UpsertWeeklyMenuTemplateRequestDto { Name = " " });
        var longName = await _menuService.CreateTemplateAsync(10, new UpsertWeeklyMenuTemplateRequestDto { Name = new string('N', 121) });
        var longDesc = await _menuService.CreateTemplateAsync(10, new UpsertWeeklyMenuTemplateRequestDto { Name = "Mẫu hợp lệ", Description = new string('D', 251) });

        emptyName.Code.Should().Be(SystemMessages.MSG01.Code);
        longName.Code.Should().Be(SystemMessages.MSG01.Code);
        longDesc.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task CreateTemplate_DuplicateName_FailsWithMSG09()
    {
        SetupRepository(new List<WeeklyMenuTemplate> { new() { Id = 1, Name = "Mẫu Tuần 1", IsActive = true } });

        var res = await _menuService.CreateTemplateAsync(10, new UpsertWeeklyMenuTemplateRequestDto { Name = "mẫu tuần 1" });

        res.Success.Should().BeFalse();
        res.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    [Fact]
    public async Task CreateTemplate_EmptyItemsInvalidDayOfWeekOrMissingDish_FailsWithMSG01()
    {
        SetupRepository(new List<WeeklyMenuTemplate>());
        SetupRepository(new List<Dish> { new() { Id = 1, Name = "Cơm" } });

        var emptyItems = await _menuService.CreateTemplateAsync(10, new UpsertWeeklyMenuTemplateRequestDto { Name = "T1", Items = new() });
        var dayZero = await _menuService.CreateTemplateAsync(10, new UpsertWeeklyMenuTemplateRequestDto
        {
            Name = "T2",
            Items = new() { new() { DayOfWeek = 0, DishId = 1 } }
        });
        var daySeven = await _menuService.CreateTemplateAsync(10, new UpsertWeeklyMenuTemplateRequestDto
        {
            Name = "T3",
            Items = new() { new() { DayOfWeek = 7, DishId = 1 } }
        });
        var missingDish = await _menuService.CreateTemplateAsync(10, new UpsertWeeklyMenuTemplateRequestDto
        {
            Name = "T4",
            Items = new() { new() { DayOfWeek = 1, DishId = 999 } }
        });

        emptyItems.Code.Should().Be(SystemMessages.MSG01.Code);
        dayZero.Code.Should().Be(SystemMessages.MSG01.Code);
        daySeven.Code.Should().Be(SystemMessages.MSG01.Code);
        missingDish.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    // ==================== 7. UpdateTemplateAsync (N/A) ====================

    [Fact]
    public async Task UpdateTemplate_ValidInput_ReplacesItemsAndLogsAudit()
    {
        var dish1 = new Dish { Id = 1, Name = "Cơm", Category = DishCategory.Starch };
        var dish2 = new Dish { Id = 2, Name = "Canh", Category = DishCategory.Soup };
        var oldItem = new WeeklyMenuTemplateItem { Id = 1, TemplateId = 10, DayOfWeek = 1, DishId = 1, Dish = dish1 };
        var template = new WeeklyMenuTemplate { Id = 10, Name = "Mẫu cũ", IsActive = true, Items = new List<WeeklyMenuTemplateItem> { oldItem } };
        SetupRepository(new List<WeeklyMenuTemplate> { template });
        SetupRepository(new List<WeeklyMenuTemplateItem> { oldItem });
        SetupRepository(new List<Dish> { dish1, dish2 });

        var res = await _menuService.UpdateTemplateAsync(10, 99, new UpsertWeeklyMenuTemplateRequestDto
        {
            Name = "Mẫu mới",
            Description = "Đã cập nhật",
            IsActive = true,
            Items = new List<WeeklyMenuTemplateItemInputDto>
            {
                new() { DayOfWeek = 2, DishId = 2, SortOrder = 1 }
            }
        });

        res.Success.Should().BeTrue();
        template.Name.Should().Be("Mẫu mới");
        template.Items.Should().ContainSingle(i => i.DishId == 2 && i.DayOfWeek == 2);
        AuditServiceMock.Verify(a => a.LogActionAsync(99, AuditActions.LunchMenuTemplateUpdate, nameof(WeeklyMenuTemplate), "10", It.IsAny<object?>(), It.IsAny<object?>(), null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateTemplate_NotFound_FailsWithMSG11()
    {
        SetupRepository(new List<WeeklyMenuTemplate>());

        var res = await _menuService.UpdateTemplateAsync(999, 10, new UpsertWeeklyMenuTemplateRequestDto { Name = "Mẫu" });

        res.Success.Should().BeFalse();
        res.Code.Should().Be(SystemMessages.MSG11.Code);
    }

    [Fact]
    public async Task UpdateTemplate_DuplicateNameAnotherTemplate_FailsWithMSG09()
    {
        SetupRepository(new List<WeeklyMenuTemplate>
        {
            new() { Id = 1, Name = "Mẫu 1", Items = new List<WeeklyMenuTemplateItem>() },
            new() { Id = 2, Name = "Mẫu 2", Items = new List<WeeklyMenuTemplateItem>() }
        });

        var res = await _menuService.UpdateTemplateAsync(1, 10, new UpsertWeeklyMenuTemplateRequestDto { Name = "mẫu 2" });

        res.Success.Should().BeFalse();
        res.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    [Fact]
    public async Task UpdateTemplate_InvalidInputOrMissingDish_FailsWithMSG01()
    {
        SetupRepository(new List<WeeklyMenuTemplate> { new() { Id = 1, Name = "Mẫu 1", Items = new List<WeeklyMenuTemplateItem>() } });
        SetupRepository(new List<Dish>());

        var emptyName = await _menuService.UpdateTemplateAsync(1, 10, new UpsertWeeklyMenuTemplateRequestDto { Name = "" });
        var longDesc = await _menuService.UpdateTemplateAsync(1, 10, new UpsertWeeklyMenuTemplateRequestDto { Name = "Mẫu 1", Description = new string('X', 251) });
        var missingDish = await _menuService.UpdateTemplateAsync(1, 10, new UpsertWeeklyMenuTemplateRequestDto
        {
            Name = "Mẫu 1",
            Items = new() { new() { DayOfWeek = 1, DishId = 999 } }
        });

        emptyName.Code.Should().Be(SystemMessages.MSG01.Code);
        longDesc.Code.Should().Be(SystemMessages.MSG01.Code);
        missingDish.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    // ==================== 8. DeleteTemplateAsync (N/A) ====================

    [Fact]
    public async Task DeleteTemplate_ExistingTemplate_HardDeletesAndLogsAudit()
    {
        var templates = new List<WeeklyMenuTemplate> { new() { Id = 10, Name = "Mẫu Tuần Cũ" } };
        var repo = SetupRepository(templates);

        var res = await _menuService.DeleteTemplateAsync(10, 99);

        res.Success.Should().BeTrue();
        repo.Verify(r => r.DeleteAsync(It.Is<WeeklyMenuTemplate>(t => t.Id == 10), It.IsAny<CancellationToken>()), Times.Once);
        AuditServiceMock.Verify(a => a.LogActionAsync(99, AuditActions.LunchMenuTemplateDelete, nameof(WeeklyMenuTemplate), "10", It.IsAny<object?>(), null, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteTemplate_NotFound_FailsWithMSG11()
    {
        SetupRepository(new List<WeeklyMenuTemplate>());

        var res = await _menuService.DeleteTemplateAsync(999, 99);

        res.Success.Should().BeFalse();
        res.Code.Should().Be(SystemMessages.MSG11.Code);
    }

    // ==================== 9. ApplyTemplateAsync (additional N/A/B) ====================

    [Fact]
    public async Task ApplyTemplate_OverwriteFalse_SkipsExistingAndNotServingDays()
    {
        var mon = new DateTime(2026, 11, 2);
        var tue = new DateTime(2026, 11, 3);
        var wed = new DateTime(2026, 11, 4);
        var dish = new Dish { Id = 1, Name = "Cơm", IsActive = true };
        var template = new WeeklyMenuTemplate
        {
            Id = 10, Name = "Mẫu", IsActive = true,
            Items = new List<WeeklyMenuTemplateItem>
            {
                new() { DayOfWeek = 1, DishId = 1, Dish = dish },
                new() { DayOfWeek = 2, DishId = 1, Dish = dish },
                new() { DayOfWeek = 3, DishId = 1, Dish = dish }
            }
        };
        SetupRepository(new List<WeeklyMenuTemplate> { template });
        SetupRepository(new List<SchoolCalendarDay>());
        SetupRepository(new List<LunchServiceDay>
        {
            new() { Id = 1, Date = mon, IsServing = true, IsLocked = false, Dishes = new List<LunchServiceDayDish> { new() { Id = 1, DishId = 1, Dish = dish } } },
            new() { Id = 2, Date = tue, IsServing = false, IsLocked = false }
        });
        SetupRepository(new List<LunchServiceDayDish>());

        var res = await _menuService.ApplyTemplateAsync(10, 99, new ApplyMenuTemplateRequestDto
        {
            FromDate = mon,
            ToDate = wed,
            OverwriteExistingMenus = false
        });

        res.Success.Should().BeTrue();
        res.Data!.SkippedExistingDates.Should().ContainSingle(d => d == mon);
        res.Data.SkippedLockedDates.Should().ContainSingle(d => d == tue);
        res.Data.AppliedDates.Should().ContainSingle(d => d == wed);
    }

    [Fact]
    public async Task ApplyTemplate_InvalidDateRangeOrExceeds62Days_FailsWithMSG01()
    {
        var start = new DateTime(2026, 11, 2);

        var endBefore = await _menuService.ApplyTemplateAsync(10, 99, new ApplyMenuTemplateRequestDto { FromDate = start.AddDays(1), ToDate = start });
        var over62 = await _menuService.ApplyTemplateAsync(10, 99, new ApplyMenuTemplateRequestDto { FromDate = start, ToDate = start.AddDays(63) });

        endBefore.Code.Should().Be(SystemMessages.MSG01.Code);
        over62.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task ApplyTemplate_InvalidCutoffTime_FailsWithMSG01()
    {
        var start = new DateTime(2026, 11, 2);

        var badFormat = await _menuService.ApplyTemplateAsync(10, 99, new ApplyMenuTemplateRequestDto { FromDate = start, ToDate = start, CutoffTime = "bad" });
        var outOfRange = await _menuService.ApplyTemplateAsync(10, 99, new ApplyMenuTemplateRequestDto { FromDate = start, ToDate = start, CutoffTime = "12:00" });

        badFormat.Code.Should().Be(SystemMessages.MSG01.Code);
        outOfRange.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task ApplyTemplate_NotFoundOrInactive_FailsWithMSG11()
    {
        var start = new DateTime(2026, 11, 2);
        SetupRepository(new List<WeeklyMenuTemplate> { new() { Id = 10, Name = "Inactive", IsActive = false } });

        var notFound = await _menuService.ApplyTemplateAsync(999, 99, new ApplyMenuTemplateRequestDto { FromDate = start, ToDate = start });
        var inactive = await _menuService.ApplyTemplateAsync(10, 99, new ApplyMenuTemplateRequestDto { FromDate = start, ToDate = start });

        notFound.Code.Should().Be(SystemMessages.MSG11.Code);
        inactive.Code.Should().Be(SystemMessages.MSG11.Code);
    }

    [Fact]
    public async Task ApplyTemplate_Exact62DaysAndMissingWeekdayInTemplate_SucceedsAndSkipsMissingDay()
    {
        var start = new DateTime(2026, 11, 2); // Monday
        var dish = new Dish { Id = 1, Name = "Cơm", IsActive = true };
        var template = new WeeklyMenuTemplate
        {
            Id = 10, Name = "Chỉ Thứ 2", IsActive = true,
            Items = new List<WeeklyMenuTemplateItem> { new() { DayOfWeek = 1, DishId = 1, Dish = dish } }
        };
        SetupRepository(new List<WeeklyMenuTemplate> { template });
        SetupRepository(new List<SchoolCalendarDay>());
        SetupRepository(new List<LunchServiceDay>());
        SetupRepository(new List<LunchServiceDayDish>());

        var res = await _menuService.ApplyTemplateAsync(10, 99, new ApplyMenuTemplateRequestDto
        {
            FromDate = start,
            ToDate = start.AddDays(62),
            CutoffTime = "08:00"
        });

        res.Success.Should().BeTrue();
        res.Data!.AppliedDates.Should().NotBeEmpty();
        res.Data.SkippedNonSchoolDates.Should().Contain(start.AddDays(1)); // Thứ 3 không có trong mẫu
    }

}

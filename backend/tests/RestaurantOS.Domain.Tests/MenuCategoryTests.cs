using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Tests;

public class MenuCategoryTests
{
    [Fact]
    public void Update_DefaultCourse_IsChanged()
    {
        var category = new MenuCategory("Cheese", null, 1, VatRate.Reduced, 1);

        category.Update("Cheese", null, 1, VatRate.Reduced, 4);

        Assert.Equal(4, category.DefaultCourse);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    public void NewCategory_CourseOutsideOneToTwenty_Throws(int course)
    {
        Assert.Throws<DomainException>(() => new MenuCategory("Cheese", null, 1, VatRate.Reduced, course));
    }
}

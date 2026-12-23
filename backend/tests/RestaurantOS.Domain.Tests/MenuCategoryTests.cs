using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Tests;

public class MenuCategoryTests
{
    [Fact]
    public void Update_DefaultCourse_IsChanged()
    {
        var category = new MenuCategory("Cheese", null, 1, VatRate.Reduced, Course.Course1);

        category.Update("Cheese", null, 1, VatRate.Reduced, Course.Course4);

        Assert.Equal(Course.Course4, category.DefaultCourse);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void NewCategory_CourseOutsideOneToSix_Throws(int course)
    {
        Assert.Throws<DomainException>(() => new MenuCategory("Cheese", null, 1, VatRate.Reduced, (Course)course));
    }
}

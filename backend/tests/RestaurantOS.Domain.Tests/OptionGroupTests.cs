using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;
using static RestaurantOS.Domain.Tests.TestData;

namespace RestaurantOS.Domain.Tests;

public class OptionGroupTests
{
    private static readonly OptionDetails Medium = new(null, "Medium", 0m);
    private static readonly OptionDetails Rare = new(null, "Rare", 0m);

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 3)]
    public void NewGroup_ChoicesThatCannotBeMet_Throws(int min, int max)
    {
        Assert.Throws<DomainException>(() => new OptionGroup("Doneness", min, max, 1, [Medium, Rare]));
    }

    [Fact]
    public void NewGroup_NoOptions_Throws()
    {
        Assert.Throws<DomainException>(() => new OptionGroup("Sauce", 0, 3, 1, []));
    }

    [Fact]
    public void NewGroup_SameOptionTwice_Throws()
    {
        Assert.Throws<DomainException>(() => new OptionGroup("Doneness", 1, 1, 1, [Medium, new OptionDetails(null, " medium ", 0m)]));
    }

    [Theory]
    [InlineData("Medium", -0.01)]
    [InlineData("Medium", 0.005)]
    [InlineData(" ", 0)]
    public void NewGroup_InvalidOption_Throws(string name, decimal surcharge)
    {
        Assert.Throws<DomainException>(() => new OptionGroup("Doneness", 1, 1, 1, [new OptionDetails(null, name, surcharge)]));
    }

    [Fact]
    public void Update_OptionStaysAndMoves_KeepsItsId()
    {
        var group = new OptionGroup("Doneness", 1, 1, 1, [Medium, Rare]);
        var rare = group.Options[1].Id;

        group.Update("Doneness", 1, 1, 1, [new OptionDetails(rare, "Rare", 1m), new OptionDetails(null, "Well Done", 0m)]);

        Assert.Equal(["Rare", "Well Done"], group.Options.Select(o => o.Name));
        Assert.Equal((rare, 1m), (group.Options[0].Id, group.Options[0].Surcharge));
    }

    [Fact]
    public void ChooseOptions_RequiredGroupLeftOut_ThrowsNamingIt()
    {
        var error = Assert.Throws<DomainException>(() => Steak(Doneness(), Sauces()).ChooseOptions([]));

        Assert.Contains("Doneness", error.Message);
    }

    [Theory]
    [InlineData("Medium", "Rare")]
    [InlineData("Medium", "Pepper Sauce", "Tkemali", "Walnut Sauce")]
    public void ChooseOptions_MoreThanTheMaximum_Throws(params string[] names)
    {
        var steak = Steak(Doneness(), Sauces());

        Assert.Throws<DomainException>(() => steak.ChooseOptions(Pick(steak, names)));
    }

    [Fact]
    public void ChooseOptions_OptionOfAnotherDish_Throws()
    {
        var steak = Steak(Doneness());

        Assert.Throws<DomainException>(() => steak.ChooseOptions([.. Pick(steak, "Medium"), Guid.NewGuid()]));
    }

    [Fact]
    public void ChooseOptions_AnyOrder_ComesInGroupOrder()
    {
        var steak = Steak(Sauces(), Doneness());

        var chosen = steak.ChooseOptions(Pick(steak, "Tkemali", "Rare").Reverse().ToArray());

        Assert.Equal(["Rare", "Tkemali"], chosen.Select(c => c.Option.Name));
    }

    [Fact]
    public void ChooseOptions_GroupsNotLoaded_Throws()
    {
        var steak = (MenuItem)Activator.CreateInstance(typeof(MenuItem), nonPublic: true)!;

        Assert.Throws<InvalidOperationException>(() => steak.ChooseOptions([]));
    }
}

using NUnit.Framework;
using Survivors;

/// <summary>Магазин показує числа з Resources/gear-stats.json — копії файла із сервера.</summary>
public class GearNumbersTests
{
    [Test]
    public void EveryWeaponInTheShopHasNumbers()
    {
        GearNumbers numbers = GearNumbers.Get;
        foreach (HeroInfo hero in Heroes.All) Assert.IsNotNull(numbers.Weapon(hero.Code), hero.Code);
        foreach (GearInfo gear in Gears.All)
        {
            if (gear.Hero >= 0) Assert.IsNotNull(numbers.Weapon(gear.Code), gear.Code);
            else Assert.IsNotEmpty(numbers.DescribeAmulet(gear.Code), gear.Code);
        }
    }

    [Test]
    public void ComparesWithTheHerosOwnWeapon()
    {
        string text = GearNumbers.Get.Describe("GIANT_AXE", "DWARF", "Сокира");
        StringAssert.Contains("Удар: <color=#8fe08f>30</color> <color=#a8a0a8>(сокира: 18)</color>", text);
        StringAssert.Contains("Перезарядка: <color=#f08f80>1,2 с</color>", text);
        StringAssert.Contains("Пробиває: <color=#8fe08f>5 ворогів</color>", text);
    }

    [Test]
    public void EveryHeroHasFullTalentTreeWithTexts()
    {
        foreach (HeroInfo hero in Heroes.All)
        {
            GearNumbers.TalentTree tree = GearNumbers.Get.Tree(hero.Code);
            Assert.AreEqual(15, tree.nodes.Length, hero.Code);
            foreach (GearNumbers.TalentNode node in tree.nodes) Assert.IsNotEmpty(TalentsScreen.Describe(node), node.effect);
            Assert.AreEqual(2, tree.nodes[14].cost, hero.Code);
        }
        StringAssert.Contains("кожен 4-й удар", TalentsScreen.Describe(GearNumbers.Get.Tree("KNIGHT").nodes[4]).ToLowerInvariant());
    }
}

public class ServerAddressTests
{
    [Test]
    public void AddressFromAFriendWorksWithoutSchemeAndPort()
    {
        Assert.AreEqual("http://192.168.0.15:8080", BackendApi.Normalize("192.168.0.15"));
        Assert.AreEqual("http://192.168.0.15:9000", BackendApi.Normalize(" 192.168.0.15:9000/ "));
        Assert.AreEqual("https://game.example.com", BackendApi.Normalize("https://game.example.com/"));
    }
}

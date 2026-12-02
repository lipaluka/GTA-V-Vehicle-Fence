using System;
using System.IO;
using GTA;

public class FenceSettings
{
    public int MinConditionPercent { get; private set; }
    public int VariationPercent { get; private set; }
    public int FullPriceSalesPerDay { get; private set; }
    public int DecayPercent { get; private set; }
    public int BaseXp { get; private set; }
    public int LevelXpBase { get; private set; }
    public int LevelXpStep { get; private set; }
    public int[] TierXpBonus { get; private set; }
    public int Tier2From { get; private set; }
    public int Tier3From { get; private set; }
    public int Tier4From { get; private set; }

    private static readonly string DefaultIni = string.Join(
        Environment.NewLine,
        "[Economy]",
        "MinConditionPercent=20",
        "VariationPercent=10",
        "FullPriceSalesPerDay=2",
        "DecayPercent=50",
        "",
        "[Xp]",
        "BaseXp=1000",
        "LevelXpBase=4000",
        "LevelXpStep=1000",
        "TierBonus1=100",
        "TierBonus2=250",
        "TierBonus3=500",
        "TierBonus4=800",
        "TierBonus5=1500",
        "",
        "[Tiers]",
        "Tier2From=20000",
        "Tier3From=45000",
        "Tier4From=90000",
        "");

    public static FenceSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            File.WriteAllText(path, DefaultIni);
        }

        ScriptSettings ini = ScriptSettings.Load(path);

        return new FenceSettings
        {
            MinConditionPercent = ini.GetValue("Economy", "MinConditionPercent", 20),
            VariationPercent = ini.GetValue("Economy", "VariationPercent", 10),
            FullPriceSalesPerDay = ini.GetValue("Economy", "FullPriceSalesPerDay", 2),
            DecayPercent = ini.GetValue("Economy", "DecayPercent", 50),
            BaseXp = ini.GetValue("Xp", "BaseXp", 1000),
            LevelXpBase = ini.GetValue("Xp", "LevelXpBase", 4000),
            LevelXpStep = ini.GetValue("Xp", "LevelXpStep", 1000),
            TierXpBonus = new[]
            {
                ini.GetValue("Xp", "TierBonus1", 100),
                ini.GetValue("Xp", "TierBonus2", 250),
                ini.GetValue("Xp", "TierBonus3", 500),
                ini.GetValue("Xp", "TierBonus4", 800),
                ini.GetValue("Xp", "TierBonus5", 1500)
            },
            Tier2From = ini.GetValue("Tiers", "Tier2From", 20000),
            Tier3From = ini.GetValue("Tiers", "Tier3From", 45000),
            Tier4From = ini.GetValue("Tiers", "Tier4From", 90000)
        };
    }
}

using System;
using System.Globalization;
using System.IO;
using GTA;

public class Progression
{
    public const int MaxLevel = 25;

    private const int MaxPercent = 20;
    private const string DateFormat = "yyyy-MM-dd";

    private static readonly int[][] PercentTable =
    {
        new[] { 5, 0, 0, 0, 0 },
        new[] { 7, 0, 0, 0, 0 },
        new[] { 11, 5, 0, 0, 0 },
        new[] { 15, 8, 0, 0, 0 },
        new[] { 16, 10, 5, 0, 0 },
        new[] { 17, 12, 6, 0, 0 },
        new[] { 18, 13, 7, 5, 0 },
        new[] { 19, 14, 8, 6, 0 },
        new[] { 20, 15, 9, 7, 0 },
        new[] { 20, 16, 10, 8, 5 }
    };

    private readonly FenceSettings settings;
    private readonly ScriptSettings store;
    private string lastSaleDate;
    private int salesToday;

    public int Xp { get; private set; }

    public int Level
    {
        get
        {
            int level;
            int xpIntoLevel;
            Resolve(out level, out xpIntoLevel);
            return level;
        }
    }

    public Progression(string path, FenceSettings settings)
    {
        this.settings = settings;

        if (!File.Exists(path))
        {
            File.WriteAllText(path, "[Progress]" + Environment.NewLine);
        }

        store = ScriptSettings.Load(path);
        Xp = store.GetValue("Progress", "Xp", 0);
        lastSaleDate = store.GetValue("Progress", "LastSaleDate", "");
        salesToday = store.GetValue("Progress", "SalesToday", 0);
    }

    public int GetPercent(int level, int tier)
    {
        int clamped = Math.Max(1, Math.Min(level, MaxLevel));
        int basePercent = PercentTable[Math.Min(clamped, PercentTable.Length) - 1][tier - 1];

        if (basePercent == 0)
        {
            return 0;
        }

        return Math.Min(MaxPercent, basePercent + Math.Max(0, clamped - PercentTable.Length));
    }

    public int MinLevelForTier(int tier)
    {
        for (int level = 1; level <= MaxLevel; level++)
        {
            if (GetPercent(level, tier) > 0)
            {
                return level;
            }
        }

        return MaxLevel;
    }

    public float DailyMultiplier()
    {
        int sales = SalesToday();

        if (sales < settings.FullPriceSalesPerDay)
        {
            return 1f;
        }

        return (float)Math.Pow(settings.DecayPercent / 100.0, sales - settings.FullPriceSalesPerDay + 1);
    }

    public int CalculateXp(float condition, int tier, float multiplier)
    {
        float xp = settings.BaseXp * condition + settings.TierXpBonus[tier - 1];
        return (int)Math.Round(xp * multiplier);
    }

    public void RecordSale(int xp)
    {
        int count = SalesToday();
        lastSaleDate = Today();
        salesToday = count + 1;
        Xp += xp;

        store.SetValue("Progress", "Xp", Xp);
        store.SetValue("Progress", "LastSaleDate", lastSaleDate);
        store.SetValue("Progress", "SalesToday", salesToday);
        store.Save();
    }

    public string ProgressText()
    {
        int level;
        int xpIntoLevel;
        Resolve(out level, out xpIntoLevel);

        if (level >= MaxLevel)
        {
            return "Level " + level + " (max)";
        }

        return "Level " + level + " | "
            + xpIntoLevel.ToString("N0", CultureInfo.InvariantCulture) + " / "
            + XpForNextLevel(level).ToString("N0", CultureInfo.InvariantCulture) + " XP";
    }

    private int SalesToday()
    {
        return lastSaleDate == Today() ? salesToday : 0;
    }

    private int XpForNextLevel(int level)
    {
        return settings.LevelXpBase + settings.LevelXpStep * (level - 1);
    }

    private void Resolve(out int level, out int xpIntoLevel)
    {
        level = 1;
        xpIntoLevel = Xp;

        while (level < MaxLevel && xpIntoLevel >= XpForNextLevel(level))
        {
            xpIntoLevel -= XpForNextLevel(level);
            level++;
        }
    }

    private static string Today()
    {
        return World.CurrentDate.ToString(DateFormat, CultureInfo.InvariantCulture);
    }
}

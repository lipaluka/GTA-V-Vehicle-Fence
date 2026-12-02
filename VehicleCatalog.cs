using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GTA;
using GTA.Native;

public class VehicleCatalog
{
    private const ulong ModelValueNative = 0x5873C14A52D74236;

    private static readonly Dictionary<VehicleClass, int> ClassFallbackValues = new Dictionary<VehicleClass, int>
    {
        { VehicleClass.Compacts, 25000 },
        { VehicleClass.Sedans, 25000 },
        { VehicleClass.SUVs, 30000 },
        { VehicleClass.Coupes, 40000 },
        { VehicleClass.Muscle, 50000 },
        { VehicleClass.SportsClassics, 70000 },
        { VehicleClass.Sports, 80000 },
        { VehicleClass.Super, 150000 },
        { VehicleClass.Motorcycles, 15000 },
        { VehicleClass.OffRoad, 30000 },
        { VehicleClass.Vans, 18000 },
        { VehicleClass.Utility, 15000 },
        { VehicleClass.Industrial, 15000 }
    };

    private readonly Dictionary<int, int> values = new Dictionary<int, int>();
    private readonly FenceSettings settings;

    public VehicleCatalog(string csvPath, FenceSettings settings)
    {
        this.settings = settings;

        if (!File.Exists(csvPath))
        {
            return;
        }

        foreach (string line in File.ReadLines(csvPath))
        {
            string[] parts = line.Split(',');
            int value;

            if (parts.Length < 2 || !int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                continue;
            }

            values[Game.GenerateHash(parts[0].Trim())] = value;
        }
    }

    public bool IsAccepted(VehicleClass vehicleClass)
    {
        return ClassFallbackValues.ContainsKey(vehicleClass);
    }

    public int GetValue(Vehicle vehicle)
    {
        int hash = vehicle.Model.Hash;
        int value;

        if (values.TryGetValue(hash, out value))
        {
            return value;
        }

        int nativeValue = Function.Call<int>((Hash)ModelValueNative, hash);
        if (nativeValue > 0)
        {
            return nativeValue;
        }

        return ClassFallbackValues[vehicle.ClassType];
    }

    public int GetTier(Vehicle vehicle, int value)
    {
        if (vehicle.ClassType == VehicleClass.Super)
        {
            return 5;
        }

        if (value >= settings.Tier4From)
        {
            return 4;
        }

        if (value >= settings.Tier3From)
        {
            return 3;
        }

        if (value >= settings.Tier2From)
        {
            return 2;
        }

        return 1;
    }
}

using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using GTA;
using GTA.Math;
using GTA.UI;
using iFruitAddon2;
using NativeUI;

public class VehicleFence : Script
{
    private enum State { Idle, Calling, Offering, Selling }

    private static readonly Vector3 ZoneCenter = new Vector3(487.63f, -1307.33f, 28.94f);
    private const float ZoneRadius = 5f;
    private const float ZoneHeightTolerance = 3f;
    private const float MarkerDrawDistance = 150f;
    private const float MarkerZOffset = -0.95f;
    private const float MaxSellSpeed = 1.5f;
    private const int PhoneCloseDelayMs = 1500;
    private const int OfferTimeoutMs = 60000;
    private const int FadeMs = 600;

    private readonly CustomiFruit phone = new CustomiFruit();
    private readonly Random rng = new Random();
    private readonly MenuPool menuPool = new MenuPool();
    private readonly UIMenu menu = new UIMenu("Hayes Autos", "VEHICLE OFFER");
    private readonly UIMenuItem sellItem = new UIMenuItem("Sell");
    private readonly UIMenuItem declineItem = new UIMenuItem("Decline");
    private readonly FenceSettings settings;
    private readonly VehicleCatalog catalog;
    private readonly Progression progression;

    private State state = State.Idle;
    private int stateUntil;
    private int offerExpires;
    private int offer;
    private int offerXp;
    private int tier;
    private int percent;
    private float condition;
    private float multiplier;
    private Vehicle offeredVehicle;
    private Blip blip;

    public VehicleFence()
    {
        string dataDir = Path.Combine(Directory.GetCurrentDirectory(), "scripts", "VehicleFence");
        Directory.CreateDirectory(dataDir);

        settings = FenceSettings.Load(Path.Combine(dataDir, "VehicleFence.ini"));
        catalog = new VehicleCatalog(Path.Combine(dataDir, "vehicles.csv"), settings);
        progression = new Progression(Path.Combine(dataDir, "progress.ini"), settings);

        var contact = new iFruitContact("Hayes Autos")
        {
            DialTimeout = 1000,
            Active = true,
            Icon = ContactIcon.Blank
        };
        contact.Answered += OnAnswered;
        phone.Contacts.Add(contact);

        menu.AddItem(sellItem);
        menu.AddItem(declineItem);
        menu.OnItemSelect += OnItemSelect;
        menu.OnMenuClose += OnMenuClose;
        menuPool.Add(menu);

        blip = World.CreateBlip(ZoneCenter);
        blip.Sprite = BlipSprite.Garage;
        blip.Color = BlipColor.Green;
        blip.Name = "Hayes Autos";
        blip.IsShortRange = true;

        Tick += OnTick;
        Aborted += OnAborted;
    }

    private void OnAborted(object sender, EventArgs e)
    {
        if (blip != null && blip.Exists())
        {
            blip.Delete();
        }
    }

    private void OnAnswered(iFruitContact contact)
    {
        phone.Close(PhoneCloseDelayMs);
        stateUntil = Game.GameTime + PhoneCloseDelayMs;
        state = State.Calling;
    }

    private void OnItemSelect(UIMenu sender, UIMenuItem selectedItem, int index)
    {
        if (state != State.Offering)
        {
            return;
        }

        if (selectedItem == declineItem)
        {
            menu.Visible = false;
            state = State.Idle;
            Notify("Offer declined.");
            return;
        }

        if (offeredVehicle.Speed > MaxSellSpeed)
        {
            Notify("Stop the vehicle first.");
            return;
        }

        menu.Visible = false;
        GTA.UI.Screen.FadeOut(FadeMs);
        stateUntil = Game.GameTime + FadeMs + 200;
        state = State.Selling;
    }

    private void OnMenuClose(UIMenu sender)
    {
        if (state == State.Offering)
        {
            state = State.Idle;
        }
    }

    private void OnTick(object sender, EventArgs e)
    {
        phone.Update();
        menuPool.ProcessMenus();

        Vehicle current = Game.Player.Character.CurrentVehicle;
        if (current != null && current.Position.DistanceTo2D(ZoneCenter) < MarkerDrawDistance)
        {
            DrawZoneMarker();
        }

        switch (state)
        {
            case State.Calling:
                if (Game.GameTime >= stateUntil)
                {
                    BeginOffer();
                }
                break;
            case State.Offering:
                UpdateOffer();
                break;
            case State.Selling:
                UpdateSelling();
                break;
        }
    }

    private void BeginOffer()
    {
        Vehicle vehicle = Game.Player.Character.CurrentVehicle;
        string error = Validate(vehicle);

        if (error != null)
        {
            Notify(error);
            state = State.Idle;
            return;
        }

        int value = catalog.GetValue(vehicle);
        tier = catalog.GetTier(vehicle, value);
        percent = progression.GetPercent(progression.Level, tier);

        if (percent == 0)
        {
            Notify("We don't take these yet. Needs level " + progression.MinLevelForTier(tier) + ".");
            state = State.Idle;
            return;
        }

        offeredVehicle = vehicle;
        condition = GetCondition(vehicle);
        multiplier = progression.DailyMultiplier();
        offer = CalculateOffer(value);
        offerXp = progression.CalculateXp(condition, tier, multiplier);
        offerExpires = Game.GameTime + OfferTimeoutMs;

        string description = vehicle.LocalizedName
            + " | Tier " + tier
            + " | Condition " + ((int)Math.Round(condition * 100f)).ToString(CultureInfo.InvariantCulture) + "%"
            + " | " + percent + "% of value"
            + " | +" + Format(offerXp) + " XP";

        if (multiplier < 1f)
        {
            description += " | Daily x" + multiplier.ToString("0.00", CultureInfo.InvariantCulture);
        }

        description += " | " + progression.ProgressText();

        sellItem.SetRightLabel("$" + Format(offer));
        sellItem.Description = description;
        menu.CurrentSelection = 0;
        menu.Visible = true;
        state = State.Offering;
    }

    private string Validate(Vehicle vehicle)
    {
        Ped player = Game.Player.Character;

        if (vehicle == null || player.SeatIndex != VehicleSeat.Driver)
        {
            return "Bring a car to Hayes Autos.";
        }

        if (!InZone(vehicle))
        {
            return "Park the vehicle in the marked area.";
        }

        if (vehicle.Speed > MaxSellSpeed)
        {
            return "Stop the vehicle first.";
        }

        if (!catalog.IsAccepted(vehicle.ClassType))
        {
            return "We don't take this kind of vehicle.";
        }

        return null;
    }

    private void UpdateOffer()
    {
        Vehicle current = Game.Player.Character.CurrentVehicle;
        bool valid = offeredVehicle != null
            && offeredVehicle.Exists()
            && current == offeredVehicle
            && InZone(offeredVehicle)
            && Game.GameTime < offerExpires;

        if (!valid)
        {
            menu.Visible = false;
            state = State.Idle;
        }
    }

    private void UpdateSelling()
    {
        if (Game.GameTime < stateUntil)
        {
            return;
        }

        if (offeredVehicle != null && offeredVehicle.Exists())
        {
            offeredVehicle.Delete();
        }

        int levelBefore = progression.Level;
        Game.Player.Money += offer;
        progression.RecordSale(offerXp);
        int levelAfter = progression.Level;

        Notify("Sold for $" + Format(offer) + " | +" + Format(offerXp) + " XP");

        if (levelAfter > levelBefore)
        {
            Notify("Hayes Autos: level " + levelAfter + " reached.");
        }

        GTA.UI.Screen.FadeIn(FadeMs);
        offeredVehicle = null;
        state = State.Idle;
    }

    private int CalculateOffer(int value)
    {
        float minCondition = settings.MinConditionPercent / 100f;
        float conditionFactor = minCondition + (1f - minCondition) * condition;
        float variation = rng.Next(100 - settings.VariationPercent, 100 + settings.VariationPercent + 1) / 100f;
        float raw = value * (percent / 100f) * conditionFactor * multiplier * variation;
        return Math.Max(10, (int)Math.Round(raw / 10f) * 10);
    }

    private static float Clamp01(float value)
    {
        return Math.Max(0f, Math.Min(1f, value));
    }

    private static float GetCondition(Vehicle vehicle)
    {
        float body = Clamp01(vehicle.BodyHealth / 1000f);
        float engine = Clamp01(vehicle.EngineHealth / 1000f);
        float tank = Clamp01(vehicle.PetrolTankHealth / 1000f);
        return body * 0.5f + engine * 0.35f + tank * 0.15f;
    }

    private static bool InZone(Vehicle vehicle)
    {
        Vector3 pos = vehicle.Position;
        return pos.DistanceTo2D(ZoneCenter) <= ZoneRadius && Math.Abs(pos.Z - ZoneCenter.Z) <= ZoneHeightTolerance;
    }

    private static string Format(int value)
    {
        return value.ToString("N0", CultureInfo.InvariantCulture);
    }

    private static void Notify(string text)
    {
        Notification.PostTicker(text, false);
    }

    private static void DrawZoneMarker()
    {
        World.DrawMarker(
            MarkerType.VerticalCylinder,
            new Vector3(ZoneCenter.X, ZoneCenter.Y, ZoneCenter.Z + MarkerZOffset),
            Vector3.Zero,
            Vector3.Zero,
            new Vector3(ZoneRadius * 2f, ZoneRadius * 2f, 1.2f),
            Color.FromArgb(120, 240, 200, 0));
    }
}

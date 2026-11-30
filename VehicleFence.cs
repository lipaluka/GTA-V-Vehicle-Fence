using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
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
    private const float MinConditionFactor = 0.2f;
    private const int PhoneCloseDelayMs = 1500;
    private const int OfferTimeoutMs = 60000;
    private const int FadeMs = 600;

    private static readonly Dictionary<VehicleClass, int> BasePrices = new Dictionary<VehicleClass, int>
    {
        { VehicleClass.Compacts, 800 },
        { VehicleClass.Sedans, 1200 },
        { VehicleClass.SUVs, 1800 },
        { VehicleClass.Coupes, 2500 },
        { VehicleClass.Muscle, 3000 },
        { VehicleClass.SportsClassics, 4500 },
        { VehicleClass.Sports, 6000 },
        { VehicleClass.Super, 12000 },
        { VehicleClass.Motorcycles, 2000 },
        { VehicleClass.OffRoad, 2000 },
        { VehicleClass.Vans, 1000 },
        { VehicleClass.Utility, 800 },
        { VehicleClass.Industrial, 800 }
    };

    private readonly CustomiFruit phone = new CustomiFruit();
    private readonly Random rng = new Random();
    private readonly MenuPool menuPool = new MenuPool();
    private readonly UIMenu menu = new UIMenu("Hayes Autos", "VEHICLE OFFER");
    private readonly UIMenuItem sellItem = new UIMenuItem("Sell");
    private readonly UIMenuItem declineItem = new UIMenuItem("Decline");

    private State state = State.Idle;
    private int stateUntil;
    private int offerExpires;
    private int offer;
    private float condition;
    private Vehicle offeredVehicle;
    private Blip blip;

    public VehicleFence()
    {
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
        blip.IsShortRange = false;

        Aborted += OnAborted;

        Tick += OnTick;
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
            Notification.Show("Offer declined.");
            return;
        }

        if (offeredVehicle.Speed > MaxSellSpeed)
        {
            Notification.Show("Stop the vehicle first.");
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
            Notification.Show(error);
            state = State.Idle;
            return;
        }

        offeredVehicle = vehicle;
        condition = GetCondition(vehicle);
        offer = CalculateOffer(vehicle, condition);
        offerExpires = Game.GameTime + OfferTimeoutMs;
        sellItem.SetRightLabel("$" + offer.ToString("N0", CultureInfo.InvariantCulture));
        sellItem.Description = offeredVehicle.LocalizedName + " | Condition " + ((int)(condition * 100f)).ToString(CultureInfo.InvariantCulture) + "%";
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

        if (!BasePrices.ContainsKey(vehicle.ClassType))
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

        Game.Player.Money += offer;
        Notification.Show("Sold for $" + offer.ToString("N0", CultureInfo.InvariantCulture));

        GTA.UI.Screen.FadeIn(FadeMs);
        offeredVehicle = null;
        state = State.Idle;
    }

    private static bool InZone(Vehicle vehicle)
    {
        Vector3 pos = vehicle.Position;
        return pos.DistanceTo2D(ZoneCenter) <= ZoneRadius && Math.Abs(pos.Z - ZoneCenter.Z) <= ZoneHeightTolerance;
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

    private int CalculateOffer(Vehicle vehicle, float vehicleCondition)
    {
        int basePrice = BasePrices[vehicle.ClassType];
        float variation = rng.Next(90, 111) / 100f;
        float factor = MinConditionFactor + (1f - MinConditionFactor) * vehicleCondition;
        float raw = basePrice * factor * variation;
        return (int)Math.Round(raw / 10f) * 10;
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

    private void OnAborted(object sender, EventArgs e)
    {
        if (blip != null && blip.Exists())
        {
            blip.Delete();
        }
    }


}
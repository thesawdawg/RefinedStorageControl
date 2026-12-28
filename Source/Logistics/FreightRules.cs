using System;

namespace RefinedStorageControl.Logistics
{
    /// <summary>Balance values for one flight, taken from the host's settings.</summary>
    public sealed class FreightRules
    {
        public int CourierSlots = 8;
        public int BufferSlots = 16;
        public double MaxRange = 10000;
        public double BlocksPerSecond = 20;
        public double ChargeSecondsPer100 = 1;
        public double FuelPer100 = 5;

        // Even a dock next door needs time to take off and land.
        private const double MinTravelSeconds = 10, MinChargeSeconds = 5;

        /// <summary>Returns the flight plan between two docks.</summary>
        public FlightPlan Plan(Dock source, Dock destination) => Plan(source, destination.X, destination.Y, destination.Z, 1);

        /// <summary>Returns the plan for a call. The base pays for both ways, so the drone can always get home.</summary>
        public FlightPlan Plan(Dock source, Beacon beacon) => Plan(source, beacon.X, beacon.Y, beacon.Z, 2);

        private FlightPlan Plan(Dock source, int x, int y, int z, int trips)
        {
            double dx = source.X - x, dy = source.Y - y, dz = source.Z - z;
            double distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            return new FlightPlan(distance, distance <= MaxRange,
                Math.Max(MinTravelSeconds, distance / BlocksPerSecond),
                Math.Max(MinChargeSeconds, distance / 100 * ChargeSecondsPer100),
                FuelPer100 <= 0 ? 0 : trips * (int)Math.Max(1, Math.Ceiling(distance / 100 * FuelPer100)));
        }
    }

    /// <summary>Distance, time and cost of one flight.</summary>
    public sealed class FlightPlan
    {
        public double Distance { get; }
        public bool InRange { get; }
        public double TravelSeconds { get; }
        public double ChargeSeconds { get; }
        public int Fuel { get; }

        public FlightPlan(double distance, bool inRange, double travelSeconds, double chargeSeconds, int fuel)
        {
            Distance = distance;
            InRange = inRange;
            TravelSeconds = travelSeconds;
            ChargeSeconds = chargeSeconds;
            Fuel = fuel;
        }
    }
}

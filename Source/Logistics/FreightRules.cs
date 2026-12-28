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

        /// <summary>Returns the flight plan between two positions.</summary>
        public FlightPlan Plan(Dock source, Dock destination)
        {
            double dx = source.X - destination.X, dy = source.Y - destination.Y, dz = source.Z - destination.Z;
            double distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            return new FlightPlan(distance, distance <= MaxRange,
                Math.Max(MinTravelSeconds, distance / BlocksPerSecond),
                Math.Max(MinChargeSeconds, distance / 100 * ChargeSecondsPer100),
                FuelPer100 <= 0 ? 0 : (int)Math.Max(1, Math.Ceiling(distance / 100 * FuelPer100)));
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

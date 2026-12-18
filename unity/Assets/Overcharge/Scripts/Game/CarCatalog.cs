using UnityEngine;

namespace Overcharge
{
    /// <summary>One playable car: its handling numbers, the bars shown in the Garage, price and look.</summary>
    public class CarDef
    {
        public string name, blurb;
        public int price;                       // coins; 0 = free from the start
        // Handling (see KartController for what each does)
        public float maxSpeed, acceleration, turnRate, gripNormal, gripDrift, mass;
        // Garage bars, 0..1
        public float speedBar, accelBar, handlingBar, weightBar;
        // Look (placeholder primitives until the Blender karts)
        public Color paint;
        public float width = 1f, length = 1f, height = 1f, wing = 1f;
    }

    public static class CarCatalog
    {
        public static readonly CarDef[] Cars =
        {
            new CarDef
            {
                name = "SPARK", blurb = "Balanced all-rounder. Easy to drive, hard to hate.", price = 0,
                maxSpeed = 32f, acceleration = 11.5f, turnRate = 105f, gripNormal = 7f, gripDrift = 1.6f, mass = 1.0f,
                speedBar = 0.60f, accelBar = 0.55f, handlingBar = 0.65f, weightBar = 0.50f,
                paint = new Color(1f, 0.55f, 0.1f),
            },
            new CarDef
            {
                name = "BRICK", blurb = "Heavy and stable. Shoves rivals aside and grips the road, but takes longer to get going.", price = 0,
                maxSpeed = 30.5f, acceleration = 10f, turnRate = 92f, gripNormal = 8.5f, gripDrift = 2.1f, mass = 1.7f,
                speedBar = 0.45f, accelBar = 0.40f, handlingBar = 0.50f, weightBar = 0.95f,
                paint = new Color(0.35f, 0.5f, 0.75f), width = 1.2f, length = 0.95f, height = 1.15f, wing = 0.8f,
            },
            new CarDef
            {
                name = "VIPER", blurb = "Fastest car on the grid, but slippery. Drift it and it rewards you with huge mini-turbos.", price = 250,
                maxSpeed = 35.5f, acceleration = 13.5f, turnRate = 114f, gripNormal = 5.2f, gripDrift = 1.1f, mass = 0.8f,
                speedBar = 0.92f, accelBar = 0.85f, handlingBar = 0.45f, weightBar = 0.25f,
                paint = new Color(0.65f, 0.25f, 1f), width = 0.88f, length = 1.12f, height = 0.85f, wing = 1.4f,
            },
        };

        public static CarDef Get(int index) => Cars[Mathf.Clamp(index, 0, Cars.Length - 1)];

        /// <summary>Copy a car's handling onto a kart.</summary>
        public static void Apply(KartController kart, CarDef car)
        {
            kart.maxSpeed = car.maxSpeed;
            kart.acceleration = car.acceleration;
            kart.turnRate = car.turnRate;
            kart.gripNormal = car.gripNormal;
            kart.gripDrift = car.gripDrift;
            if (kart.body != null) kart.body.mass = car.mass;
        }
    }
}

using System;

namespace Baiye.PressureFlow
{
    public enum PressureKind { Pump, Pipe, Bridge, Valve, Shutoff, Adapter, Vent }

    public sealed class PressureSpec
    {
        public readonly bool Gas;
        public readonly PressureKind Kind;
        public readonly string Id, Anim, Category;
        public readonly int Width, Height;
        public readonly float ConstructionMass;
        public PressureSpec(bool gas, PressureKind kind)
        {
            Gas = gas; Kind = kind;
            string medium = gas ? "Gas" : "Liquid";
            Id = "BaiyePressure" + medium + kind;
            Anim = "baiye_pressure_" + medium.ToLowerInvariant() + "_" + kind.ToString().ToLowerInvariant() + "_kanim";
            Category = gas ? "HVAC" : "Plumbing";
            Width = kind == PressureKind.Bridge ? 3 : kind == PressureKind.Valve || kind == PressureKind.Shutoff || kind == PressureKind.Adapter ? 2 : 1;
            Height = kind == PressureKind.Pump ? 2 : 1;
            ConstructionMass = kind == PressureKind.Pump ? 200 : kind == PressureKind.Adapter || kind == PressureKind.Vent ? 50 : 100;
        }
    }

    public static class PressureCatalog
    {
        public static readonly PressureSpec[] All = Create();
        static PressureSpec[] Create()
        {
            var result = new PressureSpec[14];
            for (int medium = 0; medium < 2; medium++)
                for (int kind = 0; kind < 7; kind++) result[medium * 7 + kind] = new PressureSpec(medium == 1, (PressureKind)kind);
            return result;
        }
        public static PressureSpec Get(bool gas, PressureKind kind) => All[(gas ? 7 : 0) + (int)kind];
    }
}

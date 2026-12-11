using System;

namespace FromNothing.Items
{
    public enum CraftResult { Success, UnknownRecipe, WrongStation, MissingInputs, OutputFull, NeedsFuel }

    /// <summary>Recipe resolved to runtime item ids (avoids asset references in simulation code).</summary>
    public readonly struct ResolvedRecipe
    {
        public readonly (int item, int count)[] Inputs;
        public readonly (int item, int count)[] Outputs;
        public readonly CraftingStation Station;
        public readonly float Seconds;

        public ResolvedRecipe((int, int)[] inputs, (int, int)[] outputs, CraftingStation station = CraftingStation.Hand, float seconds = 0f)
        {
            Inputs = inputs ?? Array.Empty<(int, int)>();
            Outputs = outputs ?? Array.Empty<(int, int)>();
            Station = station;
            Seconds = seconds;
        }

        public static bool TryResolve(RecipeDefinition r, ItemDatabase db, out ResolvedRecipe resolved)
        {
            resolved = default;
            if (r == null || db == null) return false;
            var ins = new (int, int)[r.Inputs.Length];
            var outs = new (int, int)[r.Outputs.Length];
            for (int i = 0; i < ins.Length; i++) { int id = db.GetId(r.Inputs[i].Item); if (id == 0 || r.Inputs[i].Count <= 0) return false; ins[i] = (id, r.Inputs[i].Count); }
            for (int i = 0; i < outs.Length; i++) { int id = db.GetId(r.Outputs[i].Item); if (id == 0 || r.Outputs[i].Count <= 0) return false; outs[i] = (id, r.Outputs[i].Count); }
            resolved = new ResolvedRecipe(ins, outs, r.Station, r.CraftSeconds);
            return true;
        }
    }

    public static class CraftingService
    {
        public static bool HasInputs(InventoryContainer inv, in ResolvedRecipe r)
        {
            foreach (var (item, count) in r.Inputs)
                if (inv.CountOf(item) < count) return false;
            return true;
        }

        /// <summary>
        /// Atomically consumes inputs and produces outputs. If the outputs would not fit after inputs are removed,
        /// nothing changes and <see cref="CraftResult.OutputFull"/> is returned.
        /// </summary>
        public static CraftResult TryCraft(InventoryContainer inv, in ResolvedRecipe r, CraftingStation availableStation = CraftingStation.Hand)
        {
            if (r.Inputs == null || r.Outputs == null || r.Outputs.Length == 0) return CraftResult.UnknownRecipe;
            if (r.Station != CraftingStation.Hand && r.Station != availableStation) return CraftResult.WrongStation;
            if (!HasInputs(inv, r)) return CraftResult.MissingInputs;
            var recipe = r;
            bool ok = inv.Transact(scratch =>
            {
                foreach (var (item, count) in recipe.Inputs)
                    if (!scratch.TryRemove(item, count)) return false;
                foreach (var (item, count) in recipe.Outputs)
                    if (!scratch.TryAdd(item, count)) return false;
                return true;
            });
            return ok ? CraftResult.Success : CraftResult.OutputFull;
        }
    }
}

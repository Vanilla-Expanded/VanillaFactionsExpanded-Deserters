using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace VFED;

[StaticConstructorOnStartup]
public static class ContrabandManager
{
    public static List<(ThingDef, ContrabandExtension)> AllContraband = new();
    public static Dictionary<ContrabandCategoryDef, List<(ThingDef, ContrabandExtension)>> ContrabandByCategory = new();
    public static Dictionary<ContrabandCategoryDef, bool> OpenCategories = new();
    public static Dictionary<(ThingDef, ContrabandExtension), int> ShoppingCart = new();
    public static int TotalCostIntel;
    public static int TotalCostCriticalIntel;
    public static int TotalAmount;

    private static readonly List<string> projects = new()
    {
        "ArtificialMetabolism",
        "NeuralComputation",
        "SkinHardening",
        "HealingFactors",
        "FleshShaping",
        "MolecularAnalysis",
        "CircadianInfluence"
    };

    static ContrabandManager()
    {
        foreach (var thing in from project in projects
                 from thing in DefDatabase<ResearchProjectDef>.GetNamed(project).UnlockedDefs.OfType<ThingDef>()
                 where !thing.techHediffsTags.NullOrEmpty() && thing.techHediffsTags.Any(tag => tag.StartsWith("ImplantEmpire"))
                 select thing)
            GiveExtension(thing);

        foreach (var def in DefDatabase<ThingDef>.AllDefs)
            if (def.GetModExtension<ContrabandExtension>() is { } extension || TryGiveExtension(def, out extension))
            {
                SetCostIfMissing(def, extension);
                Register(def, extension);
            }

        foreach (var category in DefDatabase<ContrabandCategoryDef>.AllDefs) OpenCategories.Add(category, false);
    }

    public static void AddToCart(ThingDef item, ContrabandExtension ext)
    {
        var key = (item, ext);
        ShoppingCart.TryGetValue(key, out var count);
        ShoppingCart[key] = count + 1;
        RecalculateTotals();
    }

    public static void RemoveFromCart(ThingDef item, ContrabandExtension ext, bool all = false)
    {
        var key = (item, ext);
        if (!ShoppingCart.TryGetValue(key, out var count)) return;
        if (all || count == 1) ShoppingCart.Remove(key);
        else ShoppingCart[key] = count - 1;
        RecalculateTotals();
    }

    public static void ClearCart()
    {
        ShoppingCart.Clear();
        RecalculateTotals();
    }

    internal static void RecalculateTotals()
    {
        TotalAmount = TotalCostIntel = TotalCostCriticalIntel = 0;
        foreach (var ((_, ext), count) in ShoppingCart)
        {
            var cost = ext.TotalIntelCost() * count;
            if (ext.useCriticalIntel) TotalCostCriticalIntel += cost;
            else TotalCostIntel += cost;
            TotalAmount += count;
        }
    }

    public static bool TryGiveExtension(ThingDef item, out ContrabandExtension ext)
    {
        if (item.GetCompProperties<CompProperties_Techprint>() != null)
        {
            ext = GiveExtension(item);
            return true;
        }

        ext = null;
        return false;
    }

    public static ContrabandExtension GiveExtension(ThingDef item, ContrabandCategoryDef category = null)
    {
        var ext = new ContrabandExtension { category = category ?? VFED_DefOf.VFED_Imperial };
        item.modExtensions ??= new();
        item.modExtensions.Add(ext);
        return ext;
    }

    public static void SetCostIfMissing(ThingDef item, ContrabandExtension ext)
    {
        if (ext.intelCost is -1 or -2) ext.intelCost = Math.Max(1, Mathf.FloorToInt(item.BaseMarketValue / (ext.useCriticalIntel ? 300 : 100)));
        if (ext.countMult is -1 or -2) ext.countMult = 1;
    }

    public static void Register(ThingDef item, ContrabandExtension ext)
    {
        if (ext.intelCost < 0 || ext.countMult < 0)
            return;
        if (ext.category == null)
        {
            Log.Warning($"[VFED] Trying to register item {item} with no contraband category, assigning VFED_Imperial as default.");
            ext.category = VFED_DefOf.VFED_Imperial;
        }

        AllContraband.Add((item, ext));
        if (!ContrabandByCategory.TryGetValue(ext.category, out var list))
        {
            list = new();
            ContrabandByCategory.Add(ext.category, list);
        }

        list.Add((item, ext));
    }
}

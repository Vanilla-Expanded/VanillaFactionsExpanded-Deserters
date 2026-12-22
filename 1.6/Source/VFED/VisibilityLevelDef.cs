using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

// ReSharper disable InconsistentNaming

namespace VFED;

public class VisibilityLevelDef : Def
{
    public float contrabandSiteTimeActiveModifier = 1;
    public float contrabandTimeToReceiveModifier = 1;
    public Texture2D Icon;
    public string iconPath;
    public float imperialResponseTime;
    public ImperialResponseDef imperialResponseType;
    public float intelCostModifier = 1;
    public List<VisibilityEffect> specialEffects;
    public IntRange visibilityRange;

    public override void PostLoad()
    {
        base.PostLoad();
        if (specialEffects != null)
            foreach (var effect in specialEffects)
                effect.PostLoadSpecial();
        LongEventHandler.ExecuteWhenFinished(delegate { Icon = ContentFinder<Texture2D>.Get(iconPath); });
    }
}

public abstract class VisibilityEffect
{
    public string label;

    public virtual void PostLoadSpecial() { }

    public virtual bool Replaces(VisibilityEffect other) => false;

    public virtual void TickRare() { }
    public virtual void TickDay() { }
    public virtual void OnActivate() { }
    public virtual void OnDeactivate() { }
    public virtual void OnLoadActive() { }
}

public class VisibilityEffect_Incident : VisibilityEffect
{
    public static HashSet<IncidentDef> ActivatedByVisibility = new();
    public static HashSet<IncidentDef> DeactivatedByVisibility = new();
    public bool becomesActive;
    public bool becomesInactive;
    public IncidentDef incident;

    public override void PostLoadSpecial()
    {
        base.PostLoadSpecial();
        LongEventHandler.ExecuteWhenFinished(delegate
        {
            if (becomesActive) ActivatedByVisibility.Add(incident);

            if (becomesInactive) DeactivatedByVisibility.Add(incident);
        });
    }

    public override bool Replaces(VisibilityEffect other) => other is VisibilityEffect_Incident { incident: var otherIncident } && incident == otherIncident;
}

public class VisibilityEffect_ArmySize : VisibilityEffect
{
    public float multiplier;

    public override bool Replaces(VisibilityEffect other) => other is VisibilityEffect_ArmySize;
}

public class VisibilityEffect_RaidChance : VisibilityEffect
{
    public float multiplier;
    public override bool Replaces(VisibilityEffect other) => other is VisibilityEffect_RaidChance;
}

public class VisibilityEffect_AerodroneBombardment : VisibilityEffect
{
    public override void OnActivate() => WorldComponent_Deserters.Instance.Bombardment.Start();

    public override void OnLoadActive() => WorldComponent_Deserters.Instance.Bombardment.Resume();

    public override void OnDeactivate() => WorldComponent_Deserters.Instance.Bombardment.Stop();
}

internal sealed class AerodroneBombardment : IExposable
{
    private int nextTick = -1;
    private bool warned;
    private bool active;

    public void Start()
    {
        active = true;
        warned = false;
        nextTick = Find.TickManager.TicksGame + Rand.Range(2 * GenDate.TicksPerDay, 3 * GenDate.TicksPerDay);
    }

    public void Resume()
    {
        if (nextTick < 0) Start();
        else active = true;
    }

    public void Stop()
    {
        active = false;
        nextTick = -1;
        warned = false;
    }

    public void Tick()
    {
        if (!active || Find.TickManager.TicksGame < nextTick) return;
        if (!warned)
        {
            warned = true;
            nextTick = Find.TickManager.TicksGame + 60f.SecondsToTicks();
            Find.LetterStack.ReceiveLetter(LetterMaker.MakeLetter("VFED.AerodroneBombardment".Translate(),
                "VFED.AerodroneBombardment.Desc".Translate(Faction.OfEmpire.NameColored), LetterDefOf.NegativeEvent, Faction.OfEmpire));
            return;
        }

        Trigger();
        if (active) Start();
    }

    public void ExposeData()
    {
        Scribe_Values.Look(ref nextTick, nameof(nextTick), -1);
        Scribe_Values.Look(ref warned, nameof(warned));
    }

    public bool TryImportLegacyEvent(string action, int tick)
    {
        var strike = action.StartsWith("Trigger.VFED.VisibilityEffect_AerodroneBombardment,", System.StringComparison.Ordinal);
        if (!strike && !action.StartsWith("Schedule.VFED.VisibilityEffect_AerodroneBombardment,", System.StringComparison.Ordinal)) return false;
        if (nextTick < 0 || tick < nextTick)
        {
            nextTick = tick;
            warned = strike;
        }

        return true;
    }

    private static void Trigger()
    {
        static bool IsPlayer(Thing t) => t.Faction.IsPlayerSafe();

        foreach (var map in Find.Maps.Where(map => map.IsPlayerHome))
        {
            var targets = new List<Thing>();
            targets.AddRange(map.listerThings.ThingsInGroup(ThingRequestGroup.AttackTarget).OfType<Building_Turret>().Where(IsPlayer));
            targets.AddRange(map.listerThings.ThingsInGroup(ThingRequestGroup.PowerTrader).OfType<Building_Battery>().Where(IsPlayer));
            targets.AddRange(map.mapPawns.FreeColonists);
            targets.AddRange(map.listerThings.ThingsInGroup(ThingRequestGroup.Bed).Where(IsPlayer));
            var items = new List<Thing>();
            ThingOwnerUtility.GetAllThingsRecursively(map, ThingRequest.ForGroup(ThingRequestGroup.HaulableEver), items, false,
                WealthWatcher.WealthItemsFilter);
            if (items.Where(item =>
                    item.SpawnedOrAnyParentSpawned && !item.PositionHeld.Fogged(map) && (item.IsInAnyStorage() || map.areaManager.Home[item.PositionHeld]))
               .TryMaxBy(item => item.MarketValue * item.stackCount, out var item))
                targets.Add(item);

            for (var i = 0; i < 5; i++)
                if (targets.TryRandomElement(out var target))
                {
                    targets.Remove(target);
                    target.Position.DoAerodroneStrike(map);
                }
        }
    }
}

public class VisibilityEffect_Goodwill : VisibilityEffect
{
    public int goodwill;

    public override void TickDay()
    {
        base.TickDay();
        if (Find.FactionManager.GetFactions().Where(x => x.CanChangeGoodwillFor(Faction.OfPlayer, goodwill)).TryRandomElement(out var faction))
            if (faction.TryAffectGoodwillWith(Faction.OfPlayer, goodwill))
                Messages.Message("VFED.GoodwillDropVisibility".Translate(faction.NameColored), MessageTypeDefOf.NegativeEvent);
    }
}

public class VisibilityEffect_GameCondition : VisibilityEffect
{
    public float durationDays;
    public GameConditionDef gameCondition;

    public override void OnLoadActive() => OnActivate();

    public override void OnActivate()
    {
        base.OnActivate();
        if (!Find.World.GameConditionManager.ActiveConditions.Any(cond =>
                cond.def == gameCondition && cond is not GameCondition_DivineInferno { BombardmentEnded: true }))
            Find.World.GameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(gameCondition, durationDays.DaysToTicks()));
    }

    public override bool Replaces(VisibilityEffect other) =>
        other is VisibilityEffect_GameCondition { gameCondition: var otherCondition } && otherCondition == gameCondition;
}

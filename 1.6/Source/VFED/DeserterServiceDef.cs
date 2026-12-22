using System;
using System.Linq;
using System.Xml;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using VFEEmpire;

namespace VFED;

public class DeserterServiceDef : Def
{
    public Texture2D Icon;
    public string iconPath;
    public int intelCost;
    public bool useCriticalIntel;
    public SoundDef soundOnSuccess;
    public MethodReference<Func<bool>> tryWorker;
    public MethodReference<Action> worker;

    public override void PostLoad()
    {
        base.PostLoad();
        LongEventHandler.ExecuteWhenFinished(() => Icon = ContentFinder<Texture2D>.Get(iconPath));
    }
}

public class MethodReference<T> where T : Delegate
{
    public T Call;

    public MethodReference() { }

    public MethodReference(string name) => Call = (T)AccessTools.Method(name).CreateDelegate(typeof(T));

    public void LoadDataFromXmlCustom(XmlNode xmlRoot)
    {
        Call = (T)AccessTools.Method(xmlRoot.InnerText).CreateDelegate(typeof(T));
    }
}

public static class DeserterServiceWorkers
{
    public static void LowerVisibility() => TryLowerVisibility();
    public static void IncreaseGoodwill() => TryIncreaseGoodwill();
    public static void DelayResponse() => TryDelayResponse();
    public static void TauntImperials() => TryTauntImperials();

    private static bool Reject(TaggedString reason)
    {
        Messages.Message(reason, MessageTypeDefOf.RejectInput, false);
        return false;
    }

    public static bool TryLowerVisibility()
    {
        if (WorldComponent_Deserters.Instance.Visibility <= 0) return Reject("VFED.VisibilityAlreadyZero".Translate());
        Utilities.ChangeVisibility(-1);
        return true;
    }

    public static void CallShuttle()
    {
        var thing = ThingMaker.MakeThing(VFED_DefOf.VFED_DeserterShuttle);
        var compShuttle = thing.TryGetComp<CompShuttle>();
        compShuttle.permitShuttle = true;
        compShuttle.acceptChildren = true;
        var transportShip = TransportShipMaker.MakeTransportShip(VFED_DefOf.VFED_Ship_DeserterShuttle, null, thing);
        var map = Find.CurrentMap;
        transportShip.ArriveAt(DropCellFinder.GetBestShuttleLandingSpot(map, EmpireUtility.Deserters), map.Parent);
        transportShip.AddJobs(ShipJobDefOf.WaitForever, ShipJobDefOf.Unload_Destination, ShipJobDefOf.FlyAway);
    }

    public static bool TryIncreaseGoodwill()
    {
        if (!Find.FactionManager.GetFactions().Where(f => f.CanChangeGoodwillFor(Faction.OfPlayer, 5) && f.PlayerGoodwill < 100)
                .TryRandomElement(out var faction))
            return Reject("VFED.NoEligibleGoodwillFaction".Translate());
        if (!faction.TryAffectGoodwillWith(Faction.OfPlayer, 5))
            return Reject("VFED.ServiceGoodwillFailed".Translate(faction.NameColored));

        Messages.Message("VFED.ServiceIncreasedGoodwill".Translate(faction.NameColored), MessageTypeDefOf.PositiveEvent);
        return true;
    }

    public static bool TryDelayResponse()
    {
        var delayed = false;
        foreach (var quest in Find.QuestManager.QuestsListForReading)
        {
            if (quest.State != QuestState.Ongoing) continue;
            foreach (var part in quest.PartsListForReading)
            {
                if (part is not QuestPart_ImperialResponse { State: QuestPartState.Enabled, responseDef: not null } response ||
                    response.responseTick <= Find.TickManager.TicksGame) continue;

                response.responseTick += 60f.SecondsToTicks();
                delayed = true;
            }
        }

        if (!delayed) return Reject("VFED.NoActiveImperialResponse".Translate());
        return true;
    }

    public static bool TryTauntImperials()
    {
        var map = Find.CurrentMap;
        var triggered = IncidentDefOf.RaidEnemy.Worker.TryExecute(new()
        {
            points = StorytellerUtility.DefaultThreatPointsNow(map),
            faction = Faction.OfEmpire,
            target = map
        });
        if (!triggered) return Reject("VFED.TauntImperialsFailed".Translate());
        return true;
    }

    public static void ChangeCritical()
    {
        var map = Find.CurrentMap;
        var intel = ThingMaker.MakeThing(VFED_DefOf.VFED_Intel);
        intel.stackCount = 10;
        DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, Gen.YieldSingle(intel), canRoofPunch: false, forbid: false, allowFogged: false,
            faction: EmpireUtility.Deserters);
    }
}

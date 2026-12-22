using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using VEF.Utils;

namespace VFED;

public static class DesertersUIUtility
{
    public static void DrawIntelCost(ref Rect inRect, string header, int intelCost, int criticalIntelCost)
    {
        using (new TextBlock(GameFont.Medium))
            Widgets.Label(inRect.TakeTopPart(30), header);

        Widgets.DrawLineHorizontal(inRect.x, inRect.yMin, inRect.width);

        var intelRect = inRect.TakeTopPart(30);
        Widgets.DrawLightHighlight(intelRect);
        if (Mouse.IsOver(intelRect)) Widgets.DrawHighlight(intelRect);
        Widgets.DefIcon(intelRect.TakeLeftPart(30).ContractedBy(1.5f), VFED_DefOf.VFED_Intel);
        Widgets.InfoCardButton(intelRect.TakeLeftPart(30).ContractedBy(3), VFED_DefOf.VFED_Intel);
        using (new TextBlock(TextAnchor.MiddleLeft))
        {
            Widgets.Label(intelRect.TakeRightPart(60), intelCost.ToString());
            intelRect.TakeLeftPart(20);
            Widgets.Label(intelRect, VFED_DefOf.VFED_Intel.LabelCap);
        }

        intelRect = inRect.TakeTopPart(30);
        if (Mouse.IsOver(intelRect)) Widgets.DrawHighlight(intelRect);
        Widgets.DefIcon(intelRect.TakeLeftPart(30).ContractedBy(1.5f), VFED_DefOf.VFED_CriticalIntel);
        Widgets.InfoCardButton(intelRect.TakeLeftPart(30).ContractedBy(3), VFED_DefOf.VFED_CriticalIntel);
        using (new TextBlock(TextAnchor.MiddleLeft))
        {
            Widgets.Label(intelRect.TakeRightPart(60), criticalIntelCost.ToString());
            intelRect.TakeLeftPart(20);
            Widgets.Label(intelRect, VFED_DefOf.VFED_CriticalIntel.LabelCap);
        }
    }

    public static bool DoPurchaseButton(Rect inRect, string text, int intelCost, int criticalIntelCost, Dialog_DeserterNetwork parent, bool forceDisabled = false)
    {
        if (!parent.HasIntel(intelCost, criticalIntelCost) || forceDisabled) GUI.color = Color.grey;
        var purchased = Widgets.ButtonText(inRect, text) && !forceDisabled && parent.TrySpendIntel(intelCost, criticalIntelCost);
        GUI.color = Color.white;
        return purchased;
    }

    public static void AcceptQuest(Quest quest, Dialog_DeserterNetwork parent)
    {
        if (quest.State != QuestState.NotYetAccepted) return;

        quest.Accept(null);
        SoundDefOf.Quest_Accepted.PlayOneShotOnCamera();
        parent.Close();
        MainButtonDefOf.Quests.Worker.Activate();
        ((MainTabWindow_Quests)MainButtonDefOf.Quests.TabWindow).Select(quest);
    }
}

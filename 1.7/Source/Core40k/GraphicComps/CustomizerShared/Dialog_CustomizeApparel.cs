using System;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Core40k;

[StaticConstructorOnStartup]
public class Dialog_CustomizeApparel : Window, ICustomizationDialog
{
    public bool Closed { get; private set; }

    private Pawn pawn;

    //Preview of an item on a stand-in pawn: nothing is applied, so there is no Accept.
    private readonly bool preview;

    Vector3 PortraitOffset = new Vector3(0f, 0f, 0.15f);

    private Vector2 apparelColorScrollPosition;
    
    private static readonly Vector2 ButSize = new Vector2(200f, 40f);

    public override Vector2 InitialSize => new Vector2(950f, 750f);
    
    private Dictionary<CustomizationTabDef, CustomizerTabDrawer>  tabDrawers = [];
    private Dictionary<CustomizationTabDef, TabRecord>  tabRecords = [];
    private readonly List<TabRecord> visibleTabRecords = [];

    private CustomizationTabDef curTab;

    private string cachedTitle;
    private string Title => cachedTitle ??= preview
        ? "BEWH.Framework.Customization.PreviewTitle".Translate(pawn.apparel.WornApparel.FirstOrDefault()?.LabelCap ?? string.Empty)
        : "StylePawn".Translate().CapitalizeFirst() + ": " + Find.ActiveLanguageWorker.WithDefiniteArticle(pawn.Name.ToStringShort, pawn.gender, plural: false, name: true).ApplyTag(TagType.Name);
    
    public Dialog_CustomizeApparel()
    {
    }

    public Dialog_CustomizeApparel(Pawn pawn, bool preview = false)
    {
        this.pawn = pawn;
        this.preview = preview;
            
        foreach (var item in pawn.apparel.WornApparel.Where(a => CustomizationTabResolver.HasAnyTab(a.def)))
        {
            //Tabs are worked out from the comps the item carries and the content that applies to
            //it. The list is owned by the resolver and already sorted - do not mutate it.
            foreach (var tabDef in CustomizationTabResolver.TabsFor(item.def))
            {
                if (!tabRecords.ContainsKey(tabDef))
                {
                    var tabRecord = new TabRecord(tabDef.label, delegate
                    {
                        curTab = tabDef;
                    //Func<bool> overload: the bool overload captures the value at construction time,
                //and curTab is only assigned after this loop, so no tab ever rendered as selected.
                }, () => curTab == tabDef);
                    tabRecords.Add(tabDef, tabRecord);
                }

                if (!tabDrawers.ContainsKey(tabDef))
                {
                    var tabDrawer = (CustomizerTabDrawer)Activator.CreateInstance(tabDef.tabDrawerClass);
                    tabDrawer.Setup(pawn);
                    tabDrawers.Add(tabDef, tabDrawer);
                }
            }
        }

        curTab = tabRecords.Keys.FirstOrFallback();
        if (!preview)
        {
            Find.TickManager.Pause();
        }
    }

    public override void DoWindowContents(Rect inRect)
    {
        //curTab is null when the pawn resolved to no tabs at all, and Dictionary.TryGetValue throws
        //on a null key rather than simply missing.
        if (curTab == null || !tabDrawers.ContainsKey(curTab))
        {
            Close();
            return;
        }

        RefreshVisibleTabs();

        Text.Font = GameFont.Medium;
        var rect = new Rect(inRect)
        {
            height = Text.LineHeight * 2f
        };
        Widgets.Label(rect, Title);
        Text.Font = GameFont.Small;
        inRect.yMin = rect.yMax + 4f;
        var rect2 = inRect;
        rect2.width *= 0.3f;
        rect2.yMax -= ButSize.y + 4f;
        DrawPawn(rect2);
        var rect3 = inRect;
        rect3.xMin = rect2.xMax + 10f;
        rect3.yMax -= ButSize.y + 4f;
        Widgets.DrawMenuSection(rect3);
        TabDrawer.DrawTabs(rect3, visibleTabRecords);
        rect3 = rect3.ContractedBy(18f);
        
        tabDrawers[curTab].DrawTab(rect3, pawn, ref apparelColorScrollPosition);
        
        DrawBottomButtons(inRect);
    }

    private void RefreshVisibleTabs()
    {
        visibleTabRecords.Clear();
        CustomizationTabDef firstVisible = null;
        var curTabVisible = false;
        foreach (var pair in tabRecords)
        {
            if (!tabDrawers[pair.Key].IsVisible(pawn))
            {
                continue;
            }

            firstVisible ??= pair.Key;
            curTabVisible |= pair.Key == curTab;
            visibleTabRecords.Add(pair.Value);
        }

        if (!curTabVisible && firstVisible != null)
        {
            curTab = firstVisible;
        }
    }

    private void DrawPawn(Rect rect)
    {
        Widgets.BeginGroup(rect);
        for (var i = 0; i < 4; i++)
        {
            var position = new Rect(0f, rect.height / 4f * i, rect.width, rect.height / 4f).ContractedBy(4f);
            var image = PortraitsCache.Get(pawn, new Vector2(position.width, position.height), new Rot4(3 - i), PortraitOffset, 1.1f, supersample: true, compensateForUIScale: true, true, true, null, null, stylingStation: true);
            GUI.DrawTexture(position, image);
        }
        Widgets.EndGroup();
    }

    private void DrawBottomButtons(Rect inRect)
    {
        if (preview)
        {
            DrawPreviewButtons(inRect);
            return;
        }

        if (Widgets.ButtonText(new Rect(inRect.x, inRect.yMax - ButSize.y, ButSize.x, ButSize.y), "Cancel".Translate()))
        {
            Close();
        }
        if (Widgets.ButtonText(new Rect(inRect.xMin + inRect.width / 2f - ButSize.x / 2f, inRect.yMax - ButSize.y, ButSize.x, ButSize.y), "Reset".Translate()))
        {
            Reset();
            SoundDefOf.Tick_Low.PlayOneShotOnCamera();
        }
        if (Widgets.ButtonText(new Rect(inRect.xMax - ButSize.x, inRect.yMax - ButSize.y, ButSize.x, ButSize.y), "Accept".Translate()))
        {
            Accept();
        }
    }

    private void DrawPreviewButtons(Rect inRect)
    {
        var bodyRect = new Rect(inRect.x, inRect.yMax - ButSize.y, ButSize.x, ButSize.y);
        if (Widgets.ButtonText(bodyRect, "BEWH.Framework.Customization.PreviewBodyType".Translate(pawn.story.bodyType.defName)))
        {
            var options = new List<FloatMenuOption>();
            foreach (var bodyType in CustomizationPreview.BodyTypes())
            {
                var local = bodyType;
                options.Add(new FloatMenuOption(local.defName, delegate
                {
                    pawn.story.bodyType = local;
                    if (local == BodyTypeDefOf.Female)
                    {
                        pawn.gender = Gender.Female;
                    }
                    else if (local == BodyTypeDefOf.Male)
                    {
                        pawn.gender = Gender.Male;
                    }
                    //The comps cache the worn graphic per body type.
                    foreach (var apparel in pawn.apparel.WornApparel)
                    {
                        foreach (var comp in apparel.GetComps<CompGraphicParent>())
                        {
                            comp.Notify_GraphicChanged();
                        }
                    }
                    pawn.Drawer.renderer.SetAllGraphicsDirty();
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
        if (Widgets.ButtonText(new Rect(inRect.xMin + inRect.width / 2f - ButSize.x / 2f, inRect.yMax - ButSize.y, ButSize.x, ButSize.y), "Reset".Translate()))
        {
            Reset();
            SoundDefOf.Tick_Low.PlayOneShotOnCamera();
        }
        if (Widgets.ButtonText(new Rect(inRect.xMax - ButSize.x, inRect.yMax - ButSize.y, ButSize.x, ButSize.y), "CloseButton".Translate()))
        {
            Close();
        }
    }

    public override void Close(bool doCloseSound = true)
    {
        if (preview)
        {
            Closed = true;
            base.Close(doCloseSound);
            if (CustomizationPreview.IsStandIn(pawn))
            {
                CustomizationPreview.Discard();
            }
            return;
        }

        foreach (var tab in tabDrawers)
        {
            tab.Value.OnClose(pawn, closeOnCancel, closeOnClickedOutside);
        }
        
        if (closeOnCancel || closeOnClickedOutside)
        {
            Reset();
        }

        Closed = true;
        base.Close(doCloseSound);
    }

    private void Reset()
    {
        foreach (var tab in tabDrawers)
        {
            tab.Value.OnReset(pawn);
        }
        
        pawn.Drawer.renderer.SetAllGraphicsDirty();
    }

    private void Accept()
    {
        DecorationWorkUtility.TryAccept(pawn, tabDrawers.Values.SelectMany(tab => tab.Comps), () => Close());
    }
}
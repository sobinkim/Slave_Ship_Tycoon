using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.UI.InGame;
using SB.UI.Fleet;
using SB.UI.Cargo;
using SB.UI.Recruitment;

public static class CaptureUIAudit
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly string Folder = Path.GetFullPath("Artifacts/UIAudit-20261026");
    static readonly List<object> Screens = new List<object>();
    static object Invoke(object o,string method,params object[] args) => o.GetType().GetMethod(method,Flags).Invoke(o,args);
    static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single();
    static object Field(object o,string name) => o.GetType().GetField(name,Flags).GetValue(o);
    static async Task Capture(string name,string provenance="Actual runtime screen")
    {
        await Task.Delay(350);
        var docs = UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude,FindObjectsSortMode.None);
        Screens.Add(new {name,provenance,timeScale=Time.timeScale,documents=docs.Select(d=>new {
            name=d.name,source=AssetDatabase.GetAssetPath(d.visualTreeAsset),
            labels=d.rootVisualElement.Query<Label>().ToList().Where(Visible).Select(l=>new {l.name,l.text,bounds=l.worldBound.ToString(),size=l.resolvedStyle.fontSize}).ToArray(),
            buttons=d.rootVisualElement.Query<Button>().ToList().Where(Visible).Select(b=>new {b.name,b.text,enabled=b.enabledInHierarchy,bounds=b.worldBound.ToString()}).ToArray()
        }).ToArray()});
        ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"Current",name+".png"));
        await Task.Delay(180);
    }
    static bool Visible(VisualElement e)
    {
        if(e.worldBound.width<=0||e.worldBound.height<=0) return false;
        for(var p=e;p!=null;p=p.parent) if(p.resolvedStyle.display==DisplayStyle.None||p.resolvedStyle.visibility==Visibility.Hidden) return false;
        return true;
    }
    public static async Task<object> Run()
    {
        if(!Application.isPlaying) throw new InvalidOperationException("Play Mode required");
        Directory.CreateDirectory(Path.Combine(Folder,"Current")); Screens.Clear();
        var main=Find<InGameToolkitScreen>(); var fleet=Find<FleetToolkitScreen>(); var cargo=Find<CargoToolkitScreen>();
        var recruit=Find<RecruitmentToolkitScreen>(); var merge=Find<FleetMergeToolkitScreen>(); var pursuit=Find<BountyPursuitController>();
        float scale=Time.timeScale; bool background=Application.runInBackground;
        Application.runInBackground=true;
        try
        {
            await Task.Delay(1500);
            await Capture("01-Battle-Upgrade");
            Time.timeScale=0f;
            var root=main.GetComponent<UIDocument>().rootVisualElement;
            var up=main.GetComponent<UpgradeToolkitPanel>();
            var click=typeof(Clickable).GetMethod("SimulateSingleClick",Flags);
            Action<Button> press=b=>click.Invoke(b.clickable,new object[]{null,0});
            press(root.Q<Button>("contentUpgradeTab")); await Capture("02-Content-Upgrades");
            press(root.Q<Button>("commonUpgradeTab"));
            var scroll=root.Q<ScrollView>("maintenanceScroll"); scroll.scrollOffset=new Vector2(0,900); await Capture("03-Upgrade-Lower"); scroll.scrollOffset=Vector2.zero;
            Invoke(main,"OpenSkills"); await Capture("04-Skills");
            Invoke(main,"OpenFleet"); await Capture("05-Fleet");
            Invoke(fleet,"SelectSlot",2); await Capture("06-Fleet-Selected");
            Invoke(fleet,"OpenMerge"); await Capture("07-Merge");
            merge.Close(); fleet.Close(); recruit.Open(); await Capture("08-Recruitment"); recruit.Close();
            cargo.Open(); await Capture("09-Cargo"); cargo.Close();
            Invoke(main,"OpenUpgrade");
            Time.timeScale=1f;
            if(pursuit.CanEnter && pursuit.Enter(0))
            {
                await Task.Delay(4900); Time.timeScale=0f; await Capture("10-Pursuit"); pursuit.Retreat();
            }
            Time.timeScale=0f;
            await Capture("11-Normal-Return");
        }
        finally
        {
            if(pursuit.IsActive) pursuit.Retreat();
            merge.Close(); fleet.Close(); recruit.Close(); cargo.Close(); Invoke(main,"OpenUpgrade");
            Time.timeScale=scale; Application.runInBackground=background;
            File.WriteAllText(Path.Combine(Folder,"Current-Screens.json"),JsonConvert.SerializeObject(Screens,Formatting.Indented));
        }
        return new {folder=Folder,captures=Screens.Count};
    }
    public static object ExportAssets()
    {
        Directory.CreateDirectory(Path.Combine(Folder,"Assets"));
        var entries=new List<object>();
        foreach(string type in new[]{"EscortShipData","CommanderSkillData","TransportItemSO"})
        foreach(string guid in AssetDatabase.FindAssets("t:"+type,new[]{"Assets/SB"}))
        {
            string path=AssetDatabase.GUIDToAssetPath(guid);var asset=AssetDatabase.LoadMainAssetAtPath(path);
            var so=new SerializedObject(asset);var it=so.GetIterator();var values=new Dictionary<string,object>();
            while(it.NextVisible(true))
            {
                if(it.propertyType==SerializedPropertyType.String) values[it.propertyPath]=it.stringValue;
                if(it.propertyType==SerializedPropertyType.Enum) values[it.propertyPath]=it.enumDisplayNames.Length>it.enumValueIndex&&it.enumValueIndex>=0?it.enumDisplayNames[it.enumValueIndex]:it.intValue.ToString();
                if(it.propertyType==SerializedPropertyType.ObjectReference && it.objectReferenceValue is Sprite sprite)
                {
                    string file=guid+"-"+it.name+".png"; ExportSprite(sprite,Path.Combine(Folder,"Assets",file));
                    values[it.propertyPath]=new{file,source=AssetDatabase.GetAssetPath(sprite)};
                }
            }
            entries.Add(new{type,path,name=asset.name,values});
        }
        File.WriteAllText(Path.Combine(Folder,"Assets.json"),JsonConvert.SerializeObject(entries,Formatting.Indented));
        var mainIcon=(Sprite)Field(Find<FleetToolkitScreen>(),"mainShipIcon");
        if(mainIcon!=null)ExportSprite(mainIcon,Path.Combine(Folder,"Assets","MainShip.png"));
        return new {count=entries.Count};
    }
    public static async Task<object> Supplement()
    {
        var main=Find<InGameToolkitScreen>();var fleet=Find<FleetToolkitScreen>();var merge=Find<FleetMergeToolkitScreen>();
        var recruit=Find<RecruitmentToolkitScreen>();var feedback=Find<InGameFeedbackToolkit>();var pursuit=Find<BountyPursuitController>();
        float scale=Time.timeScale;bool background=Application.runInBackground;Application.runInBackground=true;
        var originalLast=Field(feedback,"lastResult");
        try
        {
            await Capture("12-Battle-Restarted");Time.timeScale=0f;
            await Raw("Day-Battle");
            Invoke(main,"OpenFleet");Invoke(fleet,"OpenMerge");
            var ship=AssetDatabase.LoadAssetAtPath<SB.Scripts.Fleet.EscortShipData>("Assets/SB/Data/PlayerFleet/EscortShips/Escort_C.asset");
            Invoke(merge,"ShowResult",1L,new[]{new KeyValuePair<SB.Scripts.Fleet.EscortShipData,int>(ship,1)});
            await Task.Delay(700);await Capture("13-Merge-Result","Existing renderer with display-only sample; no merge/reward performed");
            merge.Close();fleet.Close();recruit.Open();
            var rr=recruit.GetComponent<UIDocument>().rootVisualElement;var grid=rr.Q("resultGrid");grid.Clear();
            var template=(VisualTreeAsset)Field(recruit,"cardTemplate");
            for(int i=0;i<11;i++)
            {
                var presentation=typeof(InGameToolkitScreen).Assembly.GetType("SB.UI.ShipCardPresentation");
                var card=(Button)presentation.GetMethod("Create").Invoke(null,new object[]{template,grid});
                presentation.GetMethod("Bind").Invoke(null,new object[]{card,ship,string.Empty,false});card.AddToClassList("recruitment-reward-card");
            }
            rr.Q<Label>("resultSummary").text="새 호위선 11척이 합류했습니다.\n함대에 배치하면 다음 전투부터 출전합니다.";
            rr.Q("resultPanel").RemoveFromClassList("hidden");Invoke(recruit,"SetResultActions",true);
            await Capture("14-Recruitment-Result","Existing cards with display-only 11-copy sample; no summon/purchase performed");recruit.Close();
            var result=new SaleSettlementResult(4,new[]{new CargoSaleResult(ETransportItemType.Gold,13,3,Array.Empty<SB.Scripts.SaleCurrencyReward>())},
                new[]{new SB.Scripts.SaleCurrencyReward(SB.Scripts.Currency.CurrencyType.Gold,383610000),new SB.Scripts.SaleCurrencyReward(SB.Scripts.Currency.CurrencyType.Diamond,22000),new SB.Scripts.SaleCurrencyReward(SB.Scripts.Currency.CurrencyType.Emerald,2010)});
            feedback.GetType().GetField("lastResult",Flags).SetValue(feedback,result);Invoke(feedback,"ShowSettlement",result);
            await Task.Delay(2800);await Capture("15-Settlement","Existing renderer with display-only settlement sample; no reward event or payout");Invoke(feedback,"CloseSettlement");
            Invoke(feedback,"ShowPopup",1,1,"전투 패배");Time.timeScale=1f;await Task.Delay(220);Time.timeScale=0f;await Capture("16-Stage-Popup");feedback.StopAllCoroutines();
            feedback.GetComponent<UIDocument>().rootVisualElement.Q("stagePopup").AddToClassList("hidden");
            var transition=Find<SB.UI.Shared.ScreenEntryTransition>();transition.Play((SB.UI.Shared.EntryTransitionPreset)Field(feedback,"bossEntry"));
            await Task.Delay(500);await Capture("17-Boss-Entry");transition.Cancel();
            Time.timeScale=1f;
            if(pursuit.CanEnter&&pursuit.Enter(0))
            {
                await Task.Delay(4900);Time.timeScale=0f;await Raw("Night-Battle");pursuit.Retreat();
            }
        }
        finally
        {
            if(pursuit.IsActive)pursuit.Retreat();Find<SB.UI.Shared.ScreenEntryTransition>().Cancel();
            Invoke(feedback,"CloseSettlement");feedback.GetType().GetField("lastResult",Flags).SetValue(feedback,originalLast);
            merge.Close();fleet.Close();recruit.Close();Invoke(main,"OpenUpgrade");Time.timeScale=scale;Application.runInBackground=background;
            File.WriteAllText(Path.Combine(Folder,"Supplement-Screens.json"),JsonConvert.SerializeObject(Screens,Formatting.Indented));
        }
        return new{captures=Screens.Count};
    }
    static async Task Raw(string name)
    {
        var docs=UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude,FindObjectsSortMode.None);
        var states=docs.Select(d=>d.rootVisualElement.style.visibility).ToArray();
        try{foreach(var d in docs)d.rootVisualElement.style.visibility=Visibility.Hidden;await Task.Delay(120);ScreenCapture.CaptureScreenshot(Path.Combine(Folder,name+".png"));await Task.Delay(150);}
        finally{for(int i=0;i<docs.Length;i++)docs[i].rootVisualElement.style.visibility=states[i];}
    }
    static void ExportSprite(Sprite sprite,string path)
    {
        var source=sprite.texture;var rt=RenderTexture.GetTemporary(source.width,source.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var prior=RenderTexture.active;Graphics.Blit(source,rt);RenderTexture.active=rt;var rect=sprite.rect;
        var copy=new Texture2D((int)rect.width,(int)rect.height,TextureFormat.RGBA32,false);copy.ReadPixels(rect,0,0);copy.Apply();
        File.WriteAllBytes(path,copy.EncodeToPNG());RenderTexture.active=prior;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(copy);
    }
}

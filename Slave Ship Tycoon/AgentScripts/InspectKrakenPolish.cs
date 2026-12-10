using System.Linq;
using UnityEditor;
using UnityEngine;
using SB.Scripts.Boss.Kraken;
public static class InspectKrakenPolish
{
    public static object Main()
    {
        return new{playing=EditorApplication.isPlaying,compiling=EditorApplication.isCompiling,
            prefabs=new[]{"KrakenHead","KrakenChainGuard","KrakenAnchorArm"}.Select(n=>{
                var g=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SB/Prefabs/Bosses/Kraken/"+n+".prefab");
                var so=new SerializedObject(g.GetComponent<KrakenPartPresentation>());
                var b=(SpriteRenderer)so.FindProperty("body").objectReferenceValue;
                return new{name=n,rig=so.FindProperty("visualRig").objectReferenceValue.name,water=so.FindProperty("waterlineOffset").floatValue,
                    bodyPosition=b.transform.localPosition.ToString(),scale=b.transform.lossyScale.ToString(),bounds=b.sprite.bounds.ToString(),color=b.color.ToString()};}).ToArray(),
            allShips=Object.FindObjectsByType<SB.Scripts.Ship>(FindObjectsSortMode.None).Take(2).Select(s=>new{s.name,
                renderers=s.GetComponentsInChildren<SpriteRenderer>(true).Select(r=>new{r.name,parent=r.transform.parent.name,order=r.sortingOrder}).ToArray()}).ToArray(),
            pressures=Object.FindObjectsByType<SB.Scripts.ShipHullFeedback>(FindObjectsSortMode.None).Select(f=>{
                var so=new SerializedObject(f);var hull=(SpriteRenderer)so.FindProperty("hull").objectReferenceValue;
                return new{f.name,active=so.FindProperty("hasPressure")!=null,position=hull.transform.localPosition.ToString()};}).ToArray()};
    }
}

using UnityEngine;
using UnityEngine.Rendering;

namespace SB.Scripts.Boss.Kraken
{
    // One visible, reusable contact at one ship's locked position. No damage timer.
    public sealed class KrakenAmbushView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private Sprite[] frames;
        [SerializeField] private Transform contact;
        [SerializeField] private SpriteRenderer shadow;
        [SerializeField] private LineRenderer ripple;
        [SerializeField] private SpriteRenderer waterContact;
        [SerializeField] private SortingGroup bodySorting;
        [SerializeField] private SortingGroup cueSorting;
        private KrakenAmbushTarget target;
        private KrakenAttackProfile profile;
        private Color seaColor;
        private Vector3 travelOrigin;
        private MaterialPropertyBlock properties;
        private static readonly int HitEmissionFlashId = Shader.PropertyToID("_HitEmissionFlash");
        public Vector3 ContactPosition => contact.position;

        private void Awake()=>properties=new MaterialPropertyBlock();
        private void OnDisable()=>Hide();
        public void Bind(KrakenAmbushTarget lockedTarget,KrakenAttackProfile attackProfile,Color waterColor,Vector3 origin)
        {
            target=lockedTarget;profile=attackProfile;seaColor=waterColor;travelOrigin=origin;
            float scale=profile.AmbushScale*(target.IsMainShip?profile.MainShipScaleMultiplier:1f);
            transform.localScale=new Vector3(target.Mirrored?-scale:scale,scale,1);
            bodySorting.sortingLayerID=cueSorting.sortingLayerID=target.SortingLayer;
            body.sortingLayerID=shadow.sortingLayerID=ripple.sortingLayerID=waterContact.sortingLayerID=target.SortingLayer;
            bodySorting.sortingOrder=target.SortingOrder-1;cueSorting.sortingOrder=target.SortingOrder-2;
            properties.SetFloat("_WaterY",target.WaterPosition.y);
            properties.SetFloat("_SubmergeFade",.16f);properties.SetColor("_WaterTint",seaColor);
            properties.SetFloat(HitEmissionFlashId, 0f);
            body.SetPropertyBlock(properties);Hide();
        }
        public void Hide()
        {
            body.enabled=shadow.enabled=ripple.enabled=waterContact.enabled=false;
        }
        public void Tick(KrakenAttackPhase phase,float progress,float time,float hitFlash)
        {
            Hide();
            if(target==null || phase==KrakenAttackPhase.Idle || phase==KrakenAttackPhase.Search) return;
            float warning=0,sink=0;
            int contactFrame = Mathf.RoundToInt((frames.Length - 1) * .62f);
            int pressFrame = profile.HitFraction < 1f
                ? Mathf.RoundToInt(Mathf.Lerp(contactFrame, frames.Length - 1, .22f))
                : contactFrame;
            const float pressDepth = .035f;
            if(phase==KrakenAttackPhase.Lift) warning=Mathf.SmoothStep(0,1,progress)*.5f;
            else if(phase==KrakenAttackPhase.Prepare) warning=.5f+progress*.5f;
            else if(phase==KrakenAttackPhase.Swing)
            {
                float close=Mathf.Clamp01(progress/Mathf.Max(.01f,profile.HitFraction));
                float press = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(profile.HitFraction, 1f, progress));
                float frame = Mathf.SmoothStep(0, contactFrame, close) + (pressFrame - contactFrame) * press;
                body.sprite=frames[Mathf.RoundToInt(frame)];
                sink=1-Mathf.SmoothStep(0,1,close*2) + press * pressDepth;
                warning=1-close;body.enabled=true;
            }
            else if(phase==KrakenAttackPhase.Recover && progress<=profile.ReturnHomeFraction)
            {
                float release=progress/profile.ReturnHomeFraction;
                body.sprite=frames[Mathf.RoundToInt(Mathf.SmoothStep(pressFrame,frames.Length-1,release/.65f))];
                float retreat = Mathf.SmoothStep(0,1,Mathf.Clamp01((release-.65f)/.35f));
                float hold = profile.HitFraction < 1f ? pressDepth : 0f;
                sink=Mathf.Lerp(hold, 1f, retreat);body.enabled=true;
            }
            if(body.enabled)
            {
                transform.position=target.HitPosition-body.transform.TransformVector(contact.localPosition)+Vector3.down*profile.DiveDepth*sink;
                body.color=Color.white;
                properties.SetFloat(HitEmissionFlashId, hitFlash);
                body.SetPropertyBlock(properties);
                waterContact.enabled=true;
                waterContact.transform.position=new Vector3(transform.position.x,target.WaterPosition.y,transform.position.z);
                waterContact.transform.localScale=new Vector3(profile.WarningWidth*1.2f,.14f,1);
                Color contactFoam=Color.Lerp(seaColor,Color.white,.4f);contactFoam.a=(1-sink)*.45f;
                waterContact.color=contactFoam;
            }
            if(warning<=0) return;
            Vector3 cuePosition=phase==KrakenAttackPhase.Lift?
                Vector3.Lerp(travelOrigin,target.WaterPosition,Mathf.SmoothStep(0,1,progress)):target.WaterPosition;
            shadow.enabled=ripple.enabled=true;shadow.transform.position=cuePosition;
            shadow.transform.localScale=new Vector3(profile.WarningWidth*2,profile.WarningDepth*2,1);
            shadow.color=new Color(.13f,.06f,.23f,warning*.58f);
            Color foam=Color.Lerp(seaColor,Color.white,.48f);foam.a=warning*(phase==KrakenAttackPhase.Lift?.28f:.62f);
            ripple.startColor=ripple.endColor=foam;
            for(int i=0;i<ripple.positionCount;i++)
            {
                float a=Mathf.Lerp(1.08f,1.92f,i/(float)(ripple.positionCount-1))*Mathf.PI;
                float wave=1+Mathf.Sin(a*3+time*4)*.035f;
                ripple.SetPosition(i,cuePosition+new Vector3(Mathf.Cos(a)*profile.WarningWidth*wave,Mathf.Sin(a)*profile.WarningDepth*wave,0));
            }
        }
    }
}

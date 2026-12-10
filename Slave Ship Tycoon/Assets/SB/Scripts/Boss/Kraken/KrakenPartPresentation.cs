using SB.Core;
using UnityEngine;

namespace SB.Scripts.Boss.Kraken
{
    public sealed class KrakenPartPresentation : MonoBehaviour
    {
        [SerializeField] private KrakenPartEnemy owner;
        [SerializeField] private Transform visualRig;
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private Sprite[] eyeFrames = new Sprite[0];
        [SerializeField] private Sprite attackReadyFace;
        [SerializeField] private Animator spriteAnimator;
        [SerializeField] private Transform toolGrip;
        [SerializeField] private SpriteRenderer tool;
        [SerializeField] private SpriteRenderer waterContact;
        [SerializeField] private Transform healthBar;
        [SerializeField] private Transform healthFill;
        [SerializeField] private KrakenSweepAttackCompo attack;
        [SerializeField] private ShipShieldVisual shield;
        [SerializeField, Min(.1f)] private float emergenceSeconds = 1.45f;
        [SerializeField] private float waterlineOffset = -.12f;
        [SerializeField] private UnityEngine.Rendering.SortingGroup sortingGroup;
        [SerializeField] private Vector3 rowMotionRates = new Vector3(.95f,.85f,1.1f);
        [SerializeField] private Color skinTint = Color.white;
        [Header("Head motion during fleet ambush")]
        [SerializeField, Min(0f)] private float headAttackDip = .20f;
        [SerializeField, Min(0f)] private float headAttackTilt = 5f;
        [Header("Head reaction to a lost tentacle")]
        [SerializeField, Min(.1f)] private float tentacleLossReactionSeconds = .72f;
        [SerializeField] private Vector2 tentacleLossRecoil = new Vector2(.16f, -.085f);
        [SerializeField] private float tentacleLossTilt = -6f;
        [Header("Fleet underwater ambush")]
        [SerializeField] private KrakenAmbushView ambushViewPrefab;
        private readonly System.Collections.Generic.List<KrakenAmbushView> ambushViews=new System.Collections.Generic.List<KrakenAmbushView>();
        private int homeSortingOrder;
        private float surfaceWaterY;
        private Vector3 deathBasePosition;
        private int motionRow;
        private string spriteState;
        private EntityHealth health;
        private Vector3 basePosition, baseScale, fillScale;
        private MaterialPropertyBlock properties;
        // Match the white flash timing on the regular sea-creature prefabs.
        private const float HitFlashAttackSeconds = .02f;
        private const float HitFlashReleaseSeconds = .14f;
        private static readonly int HitEmissionFlashId = Shader.PropertyToID("_HitEmissionFlash");
        private double hitFlashStartedAt = double.NegativeInfinity;
        private float hitFlashStart;
        private Color seaColor = new Color(.12f,.48f,.53f);
        private float phase, time, hit, reaction, emergenceAge, emergenceDelay, blinkRemaining, blinkAge;
        private float tentacleLossRemaining;
        private float headAttackPose;
        private bool dying;
        public bool HasEmerged => emergenceAge >= emergenceSeconds;
        public int SortingLayerId => body.sortingLayerID;
        internal SpriteRenderer BodyRenderer => body;
        public Color SeaColor => seaColor;
        internal Vector3 HeadAttackOffset { get; private set; }

        public void SetFormationDepth(int row)
        {
            motionRow=Mathf.Clamp(row,0,2);
            if(sortingGroup!=null)
            {
                sortingGroup.sortingLayerID=body.sortingLayerID;
                // The lower attack tentacle is on the camera-facing side of the head.
                sortingGroup.sortingOrder = owner.PartRole switch
                {
                    KrakenPartRole.Head => 30,
                    KrakenPartRole.Defense => 40 + motionRow * 3,
                    KrakenPartRole.Attack when motionRow == 2 => 38,
                    _ => 20 + motionRow * 3
                };
            }
            homeSortingOrder=sortingGroup!=null?sortingGroup.sortingOrder:0;
            spriteState=null;PlaySprites(IdleState(),true);
        }
        private string IdleState()=>owner.PartRole==KrakenPartRole.Defense
            ? (motionRow==0?"GuardUpper":motionRow==1?"GuardMiddle":"GuardLower") : "AttackIdle";
        private void PlaySprites(string state,bool randomStart=false)
        {
            if(spriteAnimator==null || !spriteAnimator.isActiveAndEnabled || spriteState==state) return;
            float start=randomStart?Random.value:0f;
            spriteState=state;
            bool idle=state.StartsWith("Guard") || state=="AttackIdle";
            spriteAnimator.speed=idle?rowMotionRates[motionRow]:1f;
            spriteAnimator.Play(state,0,start);
        }
        private void Awake()
        {
            basePosition=visualRig.localPosition;baseScale=visualRig.localScale;
            fillScale=healthFill.localScale;properties=new MaterialPropertyBlock();
            owner.OnHitEvent.AddListener(Hit);
            homeSortingOrder=sortingGroup!=null?sortingGroup.sortingOrder:0;
        }
        private void OnDisable()
        {
            hitFlashStartedAt = double.NegativeInfinity;
            tentacleLossRemaining = 0f;
            headAttackPose = 0f;
            HeadAttackOffset = Vector3.zero;
            if (properties != null && body != null) ApplyWater(body);
            ClearFleetAmbush();
        }
        private void OnDestroy(){if(owner!=null) owner.OnHitEvent.RemoveListener(Hit);}
        private void Hit()
        {
            if (!isActiveAndEnabled || dying) return;
            hit = 1f;
            hitFlashStart = HitFlash;
            hitFlashStartedAt = Time.timeAsDouble;
        }

        private float HitFlash
        {
            get
            {
                float elapsed = (float)(Time.timeAsDouble - hitFlashStartedAt);
                if (elapsed < HitFlashAttackSeconds)
                    return Mathf.SmoothStep(hitFlashStart, 1f, elapsed / HitFlashAttackSeconds);
                return Mathf.SmoothStep(1f, 0f, (elapsed - HitFlashAttackSeconds) / HitFlashReleaseSeconds);
            }
        }
        public void SetSeaColor(Color color)=>seaColor=color;
        public void ReactToLoss()
        {
            if (dying || owner.IsDead) return;
            tentacleLossRemaining = tentacleLossReactionSeconds;
            blinkAge = 0f;
            blinkRemaining = Random.Range(3.1f, 5.3f);
        }
        public void ReactToAttack(float strength)=>reaction=Mathf.Max(reaction,strength*.7f);
        public void ResetPose()
        {
            if(properties==null) return;
            hitFlashStartedAt = double.NegativeInfinity;
            health=owner.GetCompo<EntityHealth>();time=hit=reaction=blinkAge=0;
            tentacleLossRemaining = 0f;
            headAttackPose = 0f;
            HeadAttackOffset = Vector3.zero;
            phase=Random.Range(0,Mathf.PI*2);blinkRemaining=Random.Range(2.8f,5.2f);
            dying=false;emergenceAge=emergenceDelay=0;
            shield?.SetPresentationReady(false);
            surfaceWaterY=transform.position.y+waterlineOffset;
            ClearFleetAmbush();RestoreHomeSorting();
            visualRig.localPosition=basePosition+Vector3.down*1.2f;
            visualRig.localRotation=Quaternion.identity;visualRig.localScale=baseScale;
            body.enabled=true;body.color=skinTint;
            if(eyeFrames.Length>0) body.sprite=eyeFrames[0];
            spriteState=null;
            if(spriteAnimator!=null){spriteAnimator.enabled=true;spriteAnimator.Rebind();PlaySprites(IdleState(),true);}
            if(tool!=null){tool.enabled=false;tool.color=Color.white;}
            healthBar.gameObject.SetActive(false);waterContact.color=new Color(1,1,1,0);
            ApplyWater(body);
        }
        public void BeginEmergence(float delay)
        {
            emergenceAge = 0f;
            emergenceDelay = delay;
            shield?.SetPresentationReady(false);
        }
        public void BeginDeath()
        {
            dying=true;healthBar.gameObject.SetActive(false);
            tentacleLossRemaining = 0f;
            deathBasePosition=visualRig.localPosition;ClearFleetAmbush();
            if(spriteAnimator!=null) spriteAnimator.enabled=false;
            if(eyeFrames.Length>2) body.sprite=eyeFrames[2];
        }
        public void TickDeath(float progress)
        {
            float sink=Mathf.SmoothStep(0,1,Mathf.Clamp01(progress));
            visualRig.localPosition=deathBasePosition+Vector3.down*sink*1.5f;
            visualRig.localRotation=Quaternion.Euler(0,0,sink*16);
            body.color=new Color(skinTint.r,skinTint.g,skinTint.b,1-sink);ApplyWater(body);
            if(tool!=null){tool.color=body.color;ApplyWater(tool);}
            waterContact.color=new Color(1,1,1,(1-sink)*.5f);
        }
        public void TickLiving(float delta)
        {
            if(dying || delta<=0) return;
            bool wasEmerged = HasEmerged;
            time+=delta;
            if(emergenceDelay>0) emergenceDelay-=delta;
            else emergenceAge=Mathf.Min(emergenceSeconds,emergenceAge+delta);
            float rise=Mathf.SmoothStep(0,1,emergenceAge/emergenceSeconds);
            hit=Mathf.MoveTowards(hit,0,delta*6);reaction=Mathf.MoveTowards(reaction,0,delta*1.1f);
            bool head=owner.PartRole==KrakenPartRole.Head;
            float angle=head?Mathf.Sin(time*.9f+phase)*1.1f:0;
            float reach=0,dip=0;
            surfaceWaterY=transform.position.y+waterlineOffset;
            body.enabled=true;body.color=skinTint;
            if (attack == null || attack.Profile == null) PlaySprites(IdleState());
            angle-=hit*(head?1.2f:1.8f);
            visualRig.localPosition=basePosition+new Vector3(reach+hit*.018f,
                dip+Mathf.Sin(time*.9f+phase)*.015f-(1-rise)*1.2f-reaction*(head?.065f:.025f),0);
            visualRig.localRotation=Quaternion.Euler(0,0,angle+(head?reaction*2:0));
            visualRig.localScale=baseScale;
            if(head) TickHead(delta);
            if(tool!=null) tool.enabled=false;
            ApplyWater(body);healthBar.gameObject.SetActive(!head && rise>.7f);
            if(health!=null) healthFill.localScale=new Vector3(fillScale.x*health.NormalizedHealth,fillScale.y,fillScale.z);
            Color foam=Color.Lerp(seaColor,Color.white,.35f);foam.a=rise*.28f;
            waterContact.color=foam;
            waterContact.transform.localScale=new Vector3(head?1.45f:.85f,head?.14f:.10f,1);
            waterContact.transform.localPosition=new Vector3(reach*.65f,waterlineOffset,0);
            TickAmbush();
            if (!wasEmerged && HasEmerged) shield?.SetPresentationReady(true);
        }


        public void PrepareFleetAmbush(System.Collections.Generic.IReadOnlyList<KrakenAmbushTarget> targets)
        {
            for(int i=0;i<targets.Count;i++)
            {
                if(i>=ambushViews.Count) ambushViews.Add(Instantiate(ambushViewPrefab,transform));
                ambushViews[i].Bind(targets[i],attack.Profile,seaColor,transform.position+Vector3.up*waterlineOffset);
            }
            for(int i=targets.Count;i<ambushViews.Count;i++) ambushViews[i].Hide();
        }
        public void ClearFleetAmbush()
        {
            foreach(var view in ambushViews) if(view!=null) view.Hide();
        }
        private void RestoreIdleSprites()
        {
            if(spriteAnimator!=null && !spriteAnimator.enabled)
            {spriteAnimator.enabled=true;spriteState=null;}
            PlaySprites(IdleState());
        }
        private void SampleAttackPose(string state, float progress)
        {
            if (spriteAnimator == null || !spriteAnimator.isActiveAndEnabled) return;
            spriteAnimator.speed = 0f;
            spriteAnimator.Play(state, 0, Mathf.Min(progress, .999f));
            spriteState = null;
        }
        private void RestoreHomeSorting()
        {
            if(sortingGroup==null) return;
            sortingGroup.sortingLayerID=body.sortingLayerID;sortingGroup.sortingOrder=homeSortingOrder;
        }
        private void TickAmbush()
        {
            if(attack==null || attack.Profile==null) return;
            var p=attack.Profile;float t=attack.PhaseProgress;
            float hitFlash = HitFlash;
            foreach(var view in ambushViews) view.Tick(attack.Phase,t,time,hitFlash);
            if(tool!=null) tool.enabled=false;
            RestoreHomeSorting();
            if(attack.Phase==KrakenAttackPhase.Idle) {RestoreIdleSprites();return;}
            if(attack.Phase==KrakenAttackPhase.Search)
            {
                float gather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .42f, t));
                SampleAttackPose("AttackWindup", gather);
                float dive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.23f, 1f, t));
                visualRig.localPosition=basePosition+Vector3.down*p.DiveDepth*dive;
                body.color=skinTint;
                waterContact.color=new Color(.7f,.94f,.95f,(1-dive)*.5f);return;
            }
            if(attack.Phase!=KrakenAttackPhase.Recover || t<=p.ReturnHomeFraction)
            {body.enabled=false;waterContact.color=Color.clear;return;}
            float home=Mathf.SmoothStep(0,1,Mathf.InverseLerp(p.ReturnHomeFraction,1,t));
            SampleAttackPose("AttackRecover", home);
            visualRig.localPosition=basePosition+Vector3.down*p.DiveDepth*(1-home);
            body.enabled=true;body.color=skinTint;
            waterContact.color=new Color(.7f,.94f,.95f,home*.42f);
        }

        private void TickHead(float delta)
        {
            var encounter = owner.Encounter;
            var activeAttack = encounter != null ? encounter.ActiveAttack : null;
            TickHeadAttackMotion(activeAttack, delta);

            if (tentacleLossRemaining > 0f)
            {
                float progress = 1f - tentacleLossRemaining / tentacleLossReactionSeconds;
                tentacleLossRemaining = Mathf.Max(0f, tentacleLossRemaining - delta);
                float recoil = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .14f, progress))
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.14f, .64f, progress)));
                visualRig.localPosition += (Vector3)(tentacleLossRecoil * recoil);
                visualRig.localRotation *= Quaternion.Euler(0f, 0f, tentacleLossTilt * recoil);
                if (eyeFrames.Length >= 3) body.sprite = progress < .23f ? eyeFrames[2] : eyeFrames[1];
                return;
            }

            if (attackReadyFace != null && activeAttack?.Phase == KrakenAttackPhase.Prepare)
            {
                body.sprite = attackReadyFace;
                return;
            }

            if (eyeFrames.Length < 3) return;
            TickBlink(delta);
            if ((reaction > .28f || (encounter != null && encounter.AttackTension > .7f)) &&
                blinkRemaining > 0f) body.sprite = eyeFrames[1];
        }

        private void TickHeadAttackMotion(KrakenSweepAttackCompo activeAttack, float delta)
        {
            float progress = activeAttack != null ? activeAttack.PhaseProgress : 0f;
            headAttackPose = activeAttack?.Phase switch
            {
                KrakenAttackPhase.Swing => Mathf.SmoothStep(0f, -1f, progress / Mathf.Max(.01f, activeAttack.Profile.HitFraction)),
                KrakenAttackPhase.Recover => Mathf.SmoothStep(-1f, 0f, progress),
                _ => Mathf.MoveTowards(headAttackPose, 0f, delta * 3f)
            };

            HeadAttackOffset = new Vector3(.065f * headAttackPose, headAttackDip * headAttackPose, 0f);
            visualRig.localPosition += HeadAttackOffset;
            visualRig.localRotation *= Quaternion.Euler(0f, 0f, -headAttackTilt * headAttackPose);
        }

        private void TickBlink(float delta)
        {
            blinkRemaining-=delta;if(blinkRemaining>0){body.sprite=eyeFrames[0];return;}
            blinkAge+=delta;body.sprite=blinkAge<.045f || blinkAge>.105f?eyeFrames[1]:eyeFrames[2];
            if(blinkAge>=.16f){body.sprite=eyeFrames[0];blinkAge=0;blinkRemaining=Random.Range(3.1f,5.3f);}
        }
        private void ApplyWater(SpriteRenderer renderer)
        {
            renderer.GetPropertyBlock(properties);
            properties.SetFloat("_WaterY",surfaceWaterY);
            properties.SetFloat("_SubmergeFade",owner.PartRole==KrakenPartRole.Head?.24f:.14f);
            if (renderer == body) properties.SetFloat(HitEmissionFlashId, HitFlash);
            properties.SetColor("_WaterTint",seaColor);renderer.SetPropertyBlock(properties);
        }
    }
}

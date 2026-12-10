using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts.AttackCompo;
using SB.Scripts.Projectiles;
using UnityEngine;
using UnityEngine.Rendering;

namespace SB.Scripts.Boss.Kraken
{
    public enum KrakenAttackPhase { Idle, Search, Lift, Prepare, Swing, Recover }

    public sealed class KrakenAmbushTarget
    {
        public Ship Ship { get; }
        public EntityHealth Health { get; }
        public ShipHullFeedback Feedback { get; }
        public ShipProjectileAnchorCompo Anchors { get; }
        public int Generation { get; }
        public Vector3 HitPosition { get; }
        public Vector3 WaterPosition { get; }
        public int SortingOrder { get; }
        public int SortingLayer { get; }
        public bool IsMainShip { get; }
        public bool Mirrored { get; }
        public bool IsAlive => Ship!=null && Ship.isActiveAndEnabled && !Ship.IsDead && Ship.SpawnGeneration==Generation;
        public KrakenAmbushTarget(Ship ship,int fallbackLayer)
        {
            Ship=ship;Generation=ship.SpawnGeneration;
            Health=ship.GetCompo<EntityHealth>();Anchors=ship.GetCompo<ShipProjectileAnchorCompo>();
            Feedback=ship.GetComponent<ShipHullFeedback>();
            HitPosition=Anchors!=null?Anchors.HitPosition:ship.transform.position;
            WaterPosition=Anchors!=null?Anchors.WaterImpactPosition:HitPosition;
            var hull=ship.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>();
            var group=hull!=null?hull.GetComponentInParent<SortingGroup>():null;
            SortingOrder=group!=null?group.sortingOrder:hull!=null?hull.sortingOrder:3000;
            SortingLayer=hull!=null?hull.sortingLayerID:fallbackLayer;
            IsMainShip=ship.myShipData.ShipType==ShipType.MainShip;
            Mirrored=ship.myShipData.SpawnSlot.x%2!=0;
        }
    }

    public sealed class KrakenSweepAttackCompo : Base_ShipAttackCompo
    {
        [SerializeField] private KrakenPartEnemy part;
        [SerializeField] private KrakenAttackProfile profile;
        [SerializeField, Min(0f)] private float initialDelay = 1f;
        [SerializeField] private GameObject impactWaterPrefab;
        private readonly List<Ship> fleet=new List<Ship>();
        private readonly List<KrakenAmbushTarget> ambushTargets=new List<KrakenAmbushTarget>();
        private float remainingDelay,phaseAge;
        private bool hitApplied;
        public KrakenAttackPhase Phase { get; private set; }
        public float PhaseProgress { get; private set; }
        public KrakenAttackProfile Profile => profile;
        public IReadOnlyList<KrakenAmbushTarget> AmbushTargets => ambushTargets;
        public int AttackCount { get; private set; }
        public int LastHitTargetCount { get; private set; }

        public override void Initialize(Entity entity)
        {
            base.Initialize(entity);Bus<StageBattleInitializedEvent>.OnEvent+=BindFleet;
        }
        protected override void OnDestroy()
        {
            Bus<StageBattleInitializedEvent>.OnEvent-=BindFleet;base.OnDestroy();
        }
        private void BindFleet(StageBattleInitializedEvent evt)
        {
            bool belongs=false;
            foreach(var enemy in evt.BattleSpawnData.EnemySpawnData.Enemies) if(enemy==part) belongs=true;
            if(!belongs) return;
            fleet.Clear();
            var main=evt.BattleSpawnData.MainShip;
            if(main!=null) fleet.Add(main);
            foreach(var ship in evt.BattleSpawnData.EscortShips)
                if(ship!=null && !fleet.Contains(ship)) fleet.Add(ship);
        }
        public override void ResetAttackState()
        {
            base.ResetAttackState();Phase=KrakenAttackPhase.Idle;
            phaseAge=PhaseProgress=0;remainingDelay=initialDelay;hitApplied=false;
            AttackCount=LastHitTargetCount=0;ambushTargets.Clear();
            if(part!=null && part.Presentation!=null) part.Presentation.ClearFleetAmbush();
        }
        public void TickAttack(float delta)
        {
            if(delta<=0 || !IsBattleRunning || part.IsDead || part.Encounter==null ||
                part.Encounter.IsEnding || profile==null || !part.Presentation.HasEmerged) return;
            TickCooldown(delta);
            if(Phase==KrakenAttackPhase.Idle)
            {
                remainingDelay-=delta;
                if(remainingDelay<=0 && CanAttack && part.Encounter.CanBeginAmbush(this)) EnterAttack();
                return;
            }
            phaseAge+=delta;
            float seconds=Phase==KrakenAttackPhase.Search?profile.SearchSeconds:
                Phase==KrakenAttackPhase.Lift?profile.LiftSeconds:
                Phase==KrakenAttackPhase.Prepare?profile.PrepareSeconds:
                Phase==KrakenAttackPhase.Swing?profile.SwingSeconds:profile.RecoverySeconds;
            PhaseProgress=Mathf.Clamp01(phaseAge/Mathf.Max(.01f,seconds));
            if(Phase==KrakenAttackPhase.Swing && !hitApplied && PhaseProgress>=profile.HitFraction) Fire();
            if(PhaseProgress<1) return;
            phaseAge=PhaseProgress=0;
            if(Phase==KrakenAttackPhase.Recover)
            {
                Phase=KrakenAttackPhase.Idle;ambushTargets.Clear();
                part.Presentation.ClearFleetAmbush();OnAttackExit();
            }
            else Phase++;
        }
        protected override void OnAttackEnter()
        {
            ambushTargets.Clear();
            foreach(var ship in fleet)
                if(ship!=null && ship.isActiveAndEnabled && !ship.IsDead)
                    ambushTargets.Add(new KrakenAmbushTarget(ship,part.Presentation.SortingLayerId));
            Phase=KrakenAttackPhase.Search;phaseAge=PhaseProgress=0;hitApplied=false;
            LastHitTargetCount=0;
            part.Presentation.PrepareFleetAmbush(ambushTargets);
        }
        protected override void Fire()
        {
            if(hitApplied || !IsBattleRunning || Phase!=KrakenAttackPhase.Swing || part.IsDead ||
                part.Encounter==null || part.Encounter.IsEnding) return;
            hitApplied=true;AttackCount++;LastHitTargetCount=0;
            // A defeat event may clear the live list while ApplyDamage is running.
            var strikes=ambushTargets.ToArray();
            bool damaged=false;
            foreach(var target in strikes)
            {
                if(!IsBattleRunning || part.IsDead || part.Encounter==null || part.Encounter.IsEnding) break;
                if(target.IsAlive && target.Health!=null)
                {
                    Vector3 now=target.Anchors!=null?target.Anchors.HitPosition:target.Ship.transform.position;
                    if(((Vector2)(now-target.HitPosition)).sqrMagnitude<=profile.ContactRadius*profile.ContactRadius)
                    {
                        float before=target.Health.CurrentHealth;
                        LastHitTargetCount++;
                        target.Health.ApplyDamage(FinalAttackDamage*profile.DamageMultiplier,target.HitPosition);
                        if(target.IsAlive) target.Feedback?.PlayHeavyPress(profile.HullPressDepth,.38f,profile.HullPressRoll);
                        damaged|=target.Health!=null && target.Health.CurrentHealth<before;
                    }
                }
                if(impactWaterPrefab==null || PoolingManager.Instance==null) continue;
                var effect=PoolingManager.Instance.Get(impactWaterPrefab,target.WaterPosition,Quaternion.identity);
                effect.transform.localScale=impactWaterPrefab.transform.localScale*profile.ImpactScale;
                foreach(var renderer in effect.GetComponentsInChildren<Renderer>(true))
                {renderer.sortingLayerID=target.SortingLayer;renderer.sortingOrder=target.SortingOrder+2;}
            }
            if(part.Encounter!=null) part.Encounter.ReactToAttack(.7f);
            if(damaged) AttackImpactFeedback.ReportHit(ImpactType);
        }
    }
}

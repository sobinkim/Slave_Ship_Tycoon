using System.Collections.Generic;
using SB.Core.EventBus;
using UnityEngine;

namespace SB.Scripts.Boss.Kraken
{
    public sealed class KrakenEncounter : MonoBehaviour
    {
        [SerializeField] private KrakenPartEnemy head;
        [SerializeField] private KrakenSubmergedBody submergedBody;
        private readonly List<KrakenPartEnemy> parts = new List<KrakenPartEnemy>();
        private readonly List<KrakenSweepAttackCompo> attacks = new List<KrakenSweepAttackCompo>();
        private bool ending;
        public bool IsEnding => ending;
        public float AttackTension { get; private set; }
        public bool IsPreparingAttack => ActiveAttack?.Phase == KrakenAttackPhase.Prepare;

        internal KrakenSweepAttackCompo ActiveAttack
        {
            get
            {
                if (ending) return null;
                foreach (var attack in attacks)
                    if (attack != null && attack.isActiveAndEnabled && attack.Phase != KrakenAttackPhase.Idle)
                        return attack;
                return null;
            }
        }
        public bool CanBeginAmbush(KrakenSweepAttackCompo requester)
        {
            foreach(var attack in attacks)
                if(attack!=null && attack!=requester && attack.isActiveAndEnabled && attack.Phase!=KrakenAttackPhase.Idle)
                    return false;
            return !ending;
        }
        private void LateUpdate()
        {
            float target=0;
            if(!ending) foreach(var attack in attacks)
            {
                if(attack==null || !attack.isActiveAndEnabled) continue;
                float amount=attack.Phase==KrakenAttackPhase.Search?attack.PhaseProgress*.3f:
                    attack.Phase==KrakenAttackPhase.Lift?.3f:
                    attack.Phase==KrakenAttackPhase.Prepare?.3f+attack.PhaseProgress*.7f:
                    attack.Phase==KrakenAttackPhase.Swing?1-Mathf.Clamp01(attack.PhaseProgress/attack.Profile.HitFraction):0;
                target=Mathf.Max(target,amount);
            }
            AttackTension=Mathf.MoveTowards(AttackTension,target,Time.deltaTime*2.5f);
        }
        private void OnEnable() => Bus<StageBattleInitializedEvent>.OnEvent += Bind;
        private void OnDisable()
        {
            Bus<StageBattleInitializedEvent>.OnEvent -= Bind;
            parts.Clear();
            attacks.Clear();AttackTension=0;
        }
        private void Bind(StageBattleInitializedEvent evt)
        {
            bool ownsBattle = false;
            foreach (Enemy enemy in evt.BattleSpawnData.EnemySpawnData.Enemies)
                if (enemy == head) ownsBattle = true;
            if (!ownsBattle) return;
            ending = false;
            parts.Clear();
            attacks.Clear();AttackTension=0;
            foreach (Enemy enemy in evt.BattleSpawnData.EnemySpawnData.Enemies)
            {
                if (enemy is not KrakenPartEnemy part) continue;
                parts.Add(part);
                var attack=part.GetComponent<KrakenSweepAttackCompo>();
                if(attack!=null) attacks.Add(attack);
                part.BindEncounter(this);
                part.Presentation.SetFormationDepth(part.myShipData.SpawnSlot.y);
                part.Presentation.BeginEmergence(part.PartRole == KrakenPartRole.Head ? .05f : .2f + part.myShipData.SpawnSlot.y * .15f);
            }
            if(submergedBody!=null) submergedBody.Bind(parts);
        }
        public void PartDefeated(KrakenPartEnemy part)
        {
            if (part == head)
            {
                if (ending) return;
                ending = true;
                foreach (KrakenPartEnemy member in parts)
                    if (member != null && member != head) member.Withdraw();
            }
            else if (!ending) head.Presentation.ReactToLoss();
        }
        public void ReactToAttack(float strength)
        {
            if (ending) return;
            foreach (KrakenPartEnemy member in parts)
                if (member != null && !member.IsDead) member.Presentation.ReactToAttack(strength);
        }
    }
}

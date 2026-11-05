using System;
using System.Collections.Generic;
using SB.Scripts.Visual;
using UnityEngine;
using UnityEngine.Playables;

namespace SB.Scripts.Bounty
{
    [DefaultExecutionOrder(300)]
    [DisallowMultipleComponent]
    public sealed class BountyPursuitIntro : MonoBehaviour
    {
        [Header("Timeline")]
        [SerializeField, Tooltip("함대와 카메라의 상대 이동을 편집하는 추적 진입 Timeline입니다.")]
        private PlayableDirector director;
        [SerializeField] private Transform enemyOffsetProxy;
        [SerializeField] private Transform playerOffsetProxy;
        [SerializeField] private Transform cameraOffsetProxy;

        [Header("Scene references")]
        [SerializeField] private Transform playerFleetRoot;
        [SerializeField] private Transform enemyFleetRoot;
        [SerializeField, Tooltip("기존 주간·야간 시야를 그대로 사용합니다. 확대 배율은 변경하지 않습니다.")]
        private Camera gameplayCamera;

        [Header("Enemy awareness")]
        [SerializeField, Min(0f), Tooltip("후미부터 메인 해적선까지 발견 반응을 이어 표시하는 간격입니다.")]
        private float awarenessStaggerSeconds = .08f;
        [SerializeField, Range(0f, .2f), Tooltip("함선이 화면 가장자리에 걸친 상태에서 느낌표가 잘리지 않도록 하는 여백입니다.")]
        private float awarenessViewportInset = .04f;

        private readonly List<MovingShip> movingShips = new List<MovingShip>();
        private readonly List<AwarenessShip> awarenessShips = new List<AwarenessShip>();
        private PlayableDirector subscribedDirector;
        private Transform capturedCamera;
        private CameraImpactShake capturedShake;
        private Vector3 playerOrigin;
        private Vector3 enemyCombatPosition;
        private Vector3 enemyOriginalPosition;
        private Vector3 cameraPosition;
        private Quaternion cameraRotation;
        private bool shakeWasEnabled;
        private bool hasPoseSnapshot;
        private bool awarenessTriggered;
        private float awarenessElapsed;
        private float nextAwarenessSeconds;
        private int nextAwarenessIndex;
        private float previousAwarenessCameraX;

        private struct MovingShip
        {
            public Ship Owner;
            public Transform Parent;
            public int SpawnGeneration;
        }

        private struct AwarenessShip
        {
            public Ship Owner;
            public PursuitAwarenessEffect Effect;
            public int SpawnGeneration;
            public bool IsMainPirate;
            public Vector2Int Slot;
        }

        public bool IsPlaying { get; private set; }
        public event Action Completed;

        private void OnEnable() => SubscribeDirector();

        private void OnDisable()
        {
            Cancel();
            UnsubscribeDirector();
        }

        public bool Play(BattleSpawnData battle, Vector3 playerOrigin, Vector3 enemyCombatPosition, Enemy mainPirate)
        {
            Cancel();
            if (!isActiveAndEnabled || director == null || director.playableAsset == null ||
                playerFleetRoot == null || enemyFleetRoot == null || gameplayCamera == null ||
                enemyOffsetProxy == null || playerOffsetProxy == null || cameraOffsetProxy == null)
            {
                Debug.LogError("현상금 진입 Timeline, 이동 프록시, 함대와 카메라 참조를 확인하세요.", this);
                return false;
            }

            double duration = director.playableAsset.duration;
            if (double.IsNaN(duration) || double.IsInfinity(duration) || duration <= 0d)
            {
                Debug.LogError("현상금 진입 Timeline의 재생 길이가 필요합니다.", this);
                return false;
            }

            SubscribeDirector();
            this.playerOrigin = playerOrigin;
            this.enemyCombatPosition = enemyCombatPosition;
            enemyOriginalPosition = enemyFleetRoot.position;
            capturedCamera = gameplayCamera.transform;
            capturedShake = gameplayCamera.GetComponent<CameraImpactShake>();
            shakeWasEnabled = capturedShake != null && capturedShake.enabled;
            // OnDisable removes the shake's previous offset before the camera pose is captured.
            if (shakeWasEnabled) capturedShake.enabled = false;
            cameraPosition = capturedCamera.position;
            cameraRotation = capturedCamera.rotation;
            hasPoseSnapshot = true;

            AddMovingShip(battle.MainShip);
            foreach (Ship ship in battle.EscortShips) AddMovingShip(ship);
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies) AddMovingShip(enemy);
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies)
            {
                if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead) continue;
                var effect = enemy.GetComponentInChildren<PursuitAwarenessEffect>(true);
                if (effect == null) continue;
                awarenessShips.Add(new AwarenessShip {
                    Owner = enemy, Effect = effect, SpawnGeneration = enemy.SpawnGeneration,
                    IsMainPirate = enemy == mainPirate, Slot = enemy.myShipData.SpawnSlot
                });
            }
            awarenessShips.Sort((left, right) => {
                int main = left.IsMainPirate.CompareTo(right.IsMainPirate);
                if (main != 0) return main;
                int column = left.Slot.x.CompareTo(right.Slot.x);
                return column != 0 ? column : left.Slot.y.CompareTo(right.Slot.y);
            });

            ResetProxies();
            director.playOnAwake = false;
            director.timeUpdateMode = DirectorUpdateMode.GameTime;
            // Hold reaches the last authored frame without interpreting an external Stop as completion.
            director.extrapolationMode = DirectorWrapMode.Hold;
            director.time = 0d;
            IsPlaying = true;
            director.Evaluate();
            ApplyOffsets();
            director.Play();
            return true;
        }

        public void Cancel() => Finish(false);

        private void LateUpdate()
        {
            if (!IsPlaying) return;
            if (director == null || playerFleetRoot == null || enemyFleetRoot == null || capturedCamera == null ||
                enemyOffsetProxy == null || playerOffsetProxy == null || cameraOffsetProxy == null)
            {
                Cancel();
                return;
            }

            ApplyOffsets();
            UpdateAwareness();
            if (director.time >= director.duration - 0.0001d)
                Finish(true);
        }

        private void ApplyOffsets()
        {
            playerFleetRoot.position = playerOrigin + playerOffsetProxy.localPosition;
            enemyFleetRoot.position = enemyCombatPosition + enemyOffsetProxy.localPosition;
            // Use the captured origin every frame; camera animation and shake cannot accumulate drift.
            capturedCamera.SetPositionAndRotation(cameraPosition + cameraOffsetProxy.localPosition, cameraRotation);
        }

        private void Finish(bool completed, bool stopDirector = true)
        {
            if (!completed) ClearAwareness();
            if (!IsPlaying && !hasPoseSnapshot) return;
            IsPlaying = false;
            if (stopDirector && director != null) director.Stop();
            ResetProxies();
            if (hasPoseSnapshot)
            {
                if (playerFleetRoot != null) playerFleetRoot.position = playerOrigin;
                if (enemyFleetRoot != null)
                    enemyFleetRoot.position = completed ? enemyCombatPosition : enemyOriginalPosition;
                if (capturedCamera != null) capturedCamera.SetPositionAndRotation(cameraPosition, cameraRotation);
                if (capturedShake != null && shakeWasEnabled) capturedShake.enabled = true;
            }

            foreach (MovingShip entry in movingShips)
            {
                Ship ship = entry.Owner;
                if (ship != null && ship.isActiveAndEnabled && !ship.IsDead &&
                    ship.SpawnGeneration == entry.SpawnGeneration && ship.transform.parent == entry.Parent)
                    ship.ChangeState(ShipStateType.Idle);
            }
            movingShips.Clear();
            hasPoseSnapshot = false;
            capturedCamera = null;
            capturedShake = null;
            shakeWasEnabled = false;
            if (completed) Completed?.Invoke();
        }

        private void UpdateAwareness()
        {
            if (Time.deltaTime <= 0f || awarenessShips.Count == 0) return;
            float cameraX = cameraOffsetProxy.localPosition.x;
            bool followingPlayers = cameraX >= previousAwarenessCameraX - .0001f;
            previousAwarenessCameraX = cameraX;
            if (!awarenessTriggered)
            {
                // The initial pan passes the enemy while travelling backwards to introduce the player.
                // React when the forward pursuit shot brings the two fleets together instead.
                if (!followingPlayers) return;
                bool playerVisible = false;
                foreach (MovingShip entry in movingShips)
                    if (entry.Owner != null && !(entry.Owner is Enemy) && !entry.Owner.IsDead &&
                        entry.Owner.SpawnGeneration == entry.SpawnGeneration && IsVisible(entry.Owner.transform.position))
                    { playerVisible = true; break; }
                if (!playerVisible) return;
                bool enemyVisible = false;
                foreach (AwarenessShip entry in awarenessShips)
                    if (CanReact(entry) && IsVisible(entry.Effect.transform.position))
                    { enemyVisible = true; break; }
                if (!enemyVisible) return;
                awarenessTriggered = true;
            }
            else awarenessElapsed += Time.deltaTime;

            while (nextAwarenessIndex < awarenessShips.Count && awarenessElapsed >= nextAwarenessSeconds)
            {
                AwarenessShip entry = awarenessShips[nextAwarenessIndex];
                if (!CanReact(entry)) { nextAwarenessIndex++; continue; }
                if (!IsVisible(entry.Effect.transform.position)) break;
                entry.Effect.Play();
                nextAwarenessIndex++;
                nextAwarenessSeconds = awarenessElapsed + awarenessStaggerSeconds;
            }
        }

        private bool IsVisible(Vector3 position)
        {
            Vector3 viewport = gameplayCamera.WorldToViewportPoint(position);
            return viewport.z > 0f && viewport.x >= awarenessViewportInset && viewport.x <= 1f - awarenessViewportInset &&
                viewport.y >= awarenessViewportInset && viewport.y <= 1f - awarenessViewportInset;
        }

        private static bool CanReact(AwarenessShip entry) => entry.Owner != null && entry.Effect != null &&
            entry.Owner.isActiveAndEnabled && !entry.Owner.IsDead && entry.Owner.SpawnGeneration == entry.SpawnGeneration;

        private void ClearAwareness()
        {
            foreach (AwarenessShip entry in awarenessShips)
                if (entry.Effect != null && entry.Owner != null && entry.Owner.SpawnGeneration == entry.SpawnGeneration)
                    entry.Effect.Cancel();
            awarenessShips.Clear();
            awarenessTriggered = false;
            awarenessElapsed = nextAwarenessSeconds = 0f;
            nextAwarenessIndex = 0;
            previousAwarenessCameraX = 0f;
        }

        private void AddMovingShip(Ship ship)
        {
            if (ship == null || !ship.isActiveAndEnabled || ship.IsDead) return;
            movingShips.Add(new MovingShip {
                Owner = ship, Parent = ship.transform.parent, SpawnGeneration = ship.SpawnGeneration
            });
            ship.PrepareEncounterState();
        }

        private void ResetProxies()
        {
            if (enemyOffsetProxy != null) enemyOffsetProxy.localPosition = Vector3.zero;
            if (playerOffsetProxy != null) playerOffsetProxy.localPosition = Vector3.zero;
            if (cameraOffsetProxy != null) cameraOffsetProxy.localPosition = Vector3.zero;
        }

        private void SubscribeDirector()
        {
            if (subscribedDirector == director) return;
            UnsubscribeDirector();
            subscribedDirector = director;
            if (subscribedDirector != null) subscribedDirector.stopped += HandleDirectorStopped;
        }

        private void UnsubscribeDirector()
        {
            if (subscribedDirector != null) subscribedDirector.stopped -= HandleDirectorStopped;
            subscribedDirector = null;
        }

        private void HandleDirectorStopped(PlayableDirector stoppedDirector)
        {
            if (IsPlaying) Finish(false, false);
        }
    }
}

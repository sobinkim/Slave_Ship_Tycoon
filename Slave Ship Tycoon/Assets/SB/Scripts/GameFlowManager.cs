using SB.Core.EventBus;
using System.Collections;
using UnityEngine;

namespace SB.Scripts
{
    public enum StageRoomType
    {
        Normal,
        ChapterEnd
    }

    public class GameFlowManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ChapterDatabase chapterDatabase;
        [SerializeField] private StageSpawnManager stageSpawner;
        [SerializeField] private SB.Scripts.Visual.BossBattlePresentation bossPresentation;
        private Coroutine bossVictoryRoutine;
        private int currentChapter = 1;
        private int currentStage = 1;
        private StageRoomType currentStageType;
        private ChapterRouteType currentRouteType;
        private bool currentBattleIsBoss;
        private Coroutine _stageRestartRoutine;
        private bool isChapterTransitionPending;
        public bool IsPursuitActive { get; private set; }
        public bool IsContentTestActive { get; private set; }
        public bool CanStartPursuit => !IsPursuitActive && !IsContentTestActive && !currentBattleIsBoss &&
            !isChapterTransitionPending && currentRouteType == ChapterRouteType.Obtain && HasCombatFleet;

        public bool TryEnterPursuit()
        {
            if (!CanStartPursuit) return false;
            CancelQueuedStageRestart();
            IsPursuitActive = true;
            return true;
        }

        public void LeavePursuit(bool resumeFarming)
        {
            IsPursuitActive = false;
            if (resumeFarming) QueueStartStage();
        }

#if UNITY_EDITOR
        public bool TryBeginContentTest()
        {
            if (!CanStartPursuit)
                return false;
            CancelQueuedStageRestart();
            IsContentTestActive = true;
            return true;
        }

        public void EndContentTest()
        {
            if (!IsContentTestActive) return;
            IsContentTestActive = false;
            if (isActiveAndEnabled) QueueStartStage();
        }
#endif

        public bool HasCombatFleet => stageSpawner == null || stageSpawner.HasConfiguredEscorts;

        public bool CanStartBossBattle => HasCombatFleet && !IsPursuitActive && !IsContentTestActive && !isChapterTransitionPending &&
            !currentBattleIsBoss && chapterDatabase != null &&
            chapterDatabase.TryGetChapter(currentChapter, out ChapterContainer chapter) &&
            chapter.RouteType == ChapterRouteType.Obtain &&
            chapterDatabase.TryGetBoss(currentChapter, out StageEnemyLayout _);

        private void Awake()
        {
            if (chapterDatabase == null)
                Debug.LogError("GameFlowManager requires a chapter database.", this);
        }

        private void OnEnable()
        {
            Bus<PlayerFleetFormationChangedEvent>.OnEvent += OnFleetFormationChanged;
            Bus<StageBattleEndedEvent>.OnEvent += UpdateCurrentChapterData;
            Bus<AffterStageClearEvent>.OnEvent += HandleAfterStageClear;
        }

        private void OnDisable()
        {
            Bus<PlayerFleetFormationChangedEvent>.OnEvent -= OnFleetFormationChanged;
            Bus<StageBattleEndedEvent>.OnEvent -= UpdateCurrentChapterData;
            Bus<AffterStageClearEvent>.OnEvent -= HandleAfterStageClear;

            CancelQueuedStageRestart();
            CancelBossVictory();
        }
        private void Update()
        {
            if (!isChapterTransitionPending && _stageRestartRoutine == null && Time.timeScale > 0f && Input.GetKeyDown(KeyCode.Space))
                StartStage();
        }

        public void StartStage()
        {
            if (IsPursuitActive || IsContentTestActive) return;
            CancelBossVictory();
            if (chapterDatabase == null ||
                chapterDatabase.TryGetChapter(currentChapter, out ChapterContainer chapter) == false)
            {
                Debug.Log($"Chapter {currentChapter} data was not found. Stage loop stopped.", this);
                return;
            }

            currentRouteType = chapter.RouteType;
            currentBattleIsBoss = false;

            if (currentRouteType == ChapterRouteType.Obtain)
            {
                if (chapterDatabase.TryGetRandomWave(currentChapter, out StageEnemyLayout wave) == false)
                {
                    Debug.LogError($"No wave layouts found for Obtain Chapter {currentChapter}.", this);
                    return;
                }

                currentStage = wave.Stage;
                currentStageType = StageRoomType.Normal;
            }
            else
            {
                if (chapterDatabase.TryGetStage(currentChapter, currentStage, out StageEnemyLayout stage) == false)
                {
                    Debug.LogError($"Stage {currentChapter}-{currentStage} data was not found.", this);
                    return;
                }

                currentStageType = chapter.IsFinalStage(currentStage)
                    ? StageRoomType.ChapterEnd
                    : StageRoomType.Normal;
            }

            Debug.Log($"{currentChapter}-{currentStage} {currentRouteType} started.", this);
            RaiseStageStartedEvent();
        }

        private void OnFleetFormationChanged(PlayerFleetFormationChangedEvent evt)
        {
            if (evt.CurrentEscort == null || !CanStartPursuit || stageSpawner == null || stageSpawner.HasSpawnedEscorts)
                return;

            QueueStartStage();
        }

        public void StartBossBattle()
        {
            if (!HasCombatFleet || IsPursuitActive || IsContentTestActive) return;
            if (currentBattleIsBoss || isChapterTransitionPending)
                return;

            if (chapterDatabase == null ||
                chapterDatabase.TryGetChapter(currentChapter, out ChapterContainer chapter) == false)
            {
                Debug.LogError($"Chapter {currentChapter} data was not found. Boss battle cannot start.", this);
                return;
            }

            if (chapter.RouteType != ChapterRouteType.Obtain)
            {
                Debug.LogWarning("Boss battle can only be started during an Obtain chapter.", this);
                return;
            }

            if (chapterDatabase.TryGetBoss(currentChapter, out StageEnemyLayout _) == false)
            {
                Debug.LogError($"Boss layout was not assigned for Chapter {currentChapter}.", this);
                return;
            }

            CancelQueuedStageRestart();

            currentRouteType = chapter.RouteType;
            currentBattleIsBoss = true;
            currentStageType = StageRoomType.ChapterEnd;
            currentStage = 0;

            Debug.Log($"Chapter {currentChapter} boss battle started.", this);
            RaiseStageStartedEvent();
        }

        private bool HasFarmingChapter(int chapterNumber)
        {
            if (chapterDatabase == null ||
                !chapterDatabase.TryGetChapter(chapterNumber, out ChapterContainer chapter) ||
                chapter.RouteType != ChapterRouteType.Obtain)
                return false;

            foreach (StageEnemyLayout wave in chapter.Stages)
                if (wave != null)
                    return true;

            return false;
        }

        private void RaiseStageStartedEvent()
        {
            Bus<StageStartedEvent>.Raise(new StageStartedEvent(
                currentChapter,
                currentStage,
                currentRouteType,
                currentBattleIsBoss));
        }

        private void StageClear()
        {
            Bus<StageClearedEvent>.Raise(new StageClearedEvent(currentChapter, currentStage,currentBattleIsBoss));

            if (currentRouteType == ChapterRouteType.Obtain)
            {
                Bus<OddStageClearedEvent>.Raise(new OddStageClearedEvent(
                    currentChapter,
                    currentStage,
                    currentBattleIsBoss));
            }
            else
            {
                Bus<EvenStageClearedEvent>.Raise(new EvenStageClearedEvent(
                    currentChapter,
                    currentStage,
                    currentBattleIsBoss));
            }
        }

        private void StageFail(bool bossTimeExpired)
        {
            Bus<StageFailedEvent>.Raise(new StageFailedEvent(currentChapter, currentStage, currentBattleIsBoss, bossTimeExpired));

            if (currentRouteType == ChapterRouteType.Obtain)
            {
                Bus<OddStageFailedEvent>.Raise(new OddStageFailedEvent(
                    currentChapter,
                    currentStage,
                    currentBattleIsBoss));
            }
            else
            {
                Bus<EvenStageFailedEvent>.Raise(new EvenStageFailedEvent(
                    currentChapter,
                    currentStage,
                    currentBattleIsBoss));
            }
        }

        public void LoopClear()
        {
            isChapterTransitionPending = true;
            Bus<PlayStageClearEffectEvent>.Raise(new PlayStageClearEffectEvent(currentChapter, currentStage, currentRouteType));
        }

        private void UpdateCurrentChapterData(StageBattleEndedEvent evt)
        {
            if (IsPursuitActive || IsContentTestActive) return;
            if (bossVictoryRoutine != null) return;
            if (evt.IsClear && currentBattleIsBoss && currentRouteType == ChapterRouteType.Obtain &&
                bossPresentation != null && bossPresentation.TryPlayVictory())
            {
                isChapterTransitionPending = true;
                bossVictoryRoutine = StartCoroutine(FinishBossVictory());
                return;
            }
            if (evt.IsClear)
            {
                StageClear();

                if (currentRouteType == ChapterRouteType.Obtain && currentBattleIsBoss == false)
                {
                    QueueStartStage();
                    return;
                }

                if (currentStageType == StageRoomType.ChapterEnd)
                {
                    LoopClear();
                    return;
                   
                }
                else
                {
                    currentStage++;
                }
            }
            else
            {
                StageFail(evt.BossTimeExpired);
            }

            QueueStartStage();
        }

        private IEnumerator FinishBossVictory()
        {
            while (bossPresentation != null && bossPresentation.IsVictoryPlaying) yield return null;
            bossVictoryRoutine = null;
            if (bossPresentation == null || !bossPresentation.VictoryCompleted)
            {
                isChapterTransitionPending = false;
                yield break;
            }
            StageClear();
            LoopClear();
        }

        private void CancelBossVictory()
        {
            if (bossVictoryRoutine == null) return;
            StopCoroutine(bossVictoryRoutine);
            bossVictoryRoutine = null;
            bossPresentation?.Cancel();
            isChapterTransitionPending = false;
        }
        
        private void HandleAfterStageClear(AffterStageClearEvent evt)
        {
            if (IsPursuitActive || IsContentTestActive) return;
            isChapterTransitionPending = false;
            int nextChapter = int.MaxValue;
            if (chapterDatabase != null)
                foreach (ChapterContainer chapter in chapterDatabase.Chapters)
                    if (chapter != null && chapter.RouteType == ChapterRouteType.Obtain &&
                        chapter.Chapter > currentChapter && chapter.Chapter < nextChapter &&
                        HasFarmingChapter(chapter.Chapter))
                        nextChapter = chapter.Chapter;

            if (nextChapter != int.MaxValue)
            {
                currentChapter = nextChapter;
                Bus<ObtainChapterStartedEvent>.Raise(new ObtainChapterStartedEvent(currentChapter));
            }

            currentStage = 1;
            QueueStartStage();
        }

        private void QueueStartStage()
        {
            if (!isActiveAndEnabled) return;
            CancelQueuedStageRestart();
            _stageRestartRoutine = StartCoroutine(StartStageNextFrame());
        }

        private void CancelQueuedStageRestart()
        {
            if (_stageRestartRoutine == null)
                return;

            StopCoroutine(_stageRestartRoutine);
            _stageRestartRoutine = null;
        }

        private IEnumerator StartStageNextFrame()
        {
            yield return null;
            while (Time.timeScale == 0f ||
                (stageSpawner != null && stageSpawner.HasSinkingFlyingFish))
                yield return null;
            _stageRestartRoutine = null;
            StartStage();
        }
    }
}

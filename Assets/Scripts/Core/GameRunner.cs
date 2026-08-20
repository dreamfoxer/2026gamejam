using System;
using System.Collections.Generic;
using ArtInspector.Data;
using UnityEngine;

namespace ArtInspector.Core
{
    /// <summary>
    /// 코어와 Unity를 잇는 유일한 지점. 씬에 하나만 둔다.
    ///
    /// UI(프로그래머 B)는 <see cref="InspectionSession"/>이 아니라 <b>이 컴포넌트의 이벤트</b>를 구독한다.
    /// 재시작하면 세션 객체는 새로 만들어지지만 GameRunner는 그대로이므로,
    /// 구독을 다시 걸 필요가 없다 — 엔딩에서 "다시 시작"을 누를 때 UI가 죽는 사고를 막는다.
    ///
    /// 규칙: 판정은 <see cref="JudgeGenuine"/> / <see cref="JudgeFake"/>,
    /// 진행은 <see cref="NextDay"/> / <see cref="Restart"/> 만 호출하면 된다.
    /// 셋 다 인자가 없어서 Button의 OnClick에 그대로 꽂을 수 있다.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameRunner : MonoBehaviour
    {
        [Header("데이터")]
        [Tooltip("Day 1 ~ 7 순서대로. ArtInspector/기본 데이터 에셋 생성 메뉴로 만들 수 있다")]
        [SerializeField] List<DayConfig> days = new List<DayConfig>();
        [SerializeField] List<BaseArtworkData> baseArtworks = new List<BaseArtworkData>();
        [SerializeField] List<TellData> tellPool = new List<TellData>();

        [Header("진행")]
        [Tooltip("Start에서 자동으로 Day 1을 시작한다. 타이틀 화면을 붙였다면 끄고 StartRun()을 직접 호출할 것")]
        [SerializeField] bool autoStart = true;

        [Tooltip("Day 결산 화면 없이 곧바로 다음 Day로 넘어간다. 관통 테스트용")]
        [SerializeField] bool autoAdvanceDay;

        [Header("랜덤")]
        [Tooltip("켜면 매번 같은 그림 순서가 나온다. 버그 재현과 밸런싱 비교에 필수")]
        [SerializeField] bool useFixedSeed = true;
        [SerializeField] int seed = 12345;

        [Header("디버그")]
        [Tooltip("목숨이 줄지 않는다. 연출은 그대로 발생하고 해고만 안 된다")]
        [SerializeField] bool infiniteLives;

        [Tooltip("이 Day부터 시작한다. 1이면 정상 진행")]
        [Min(1)] [SerializeField] int startDay = 1;

        [Tooltip("진품을 섞지 않고 전부 가품으로 만든다")]
        [SerializeField] bool forceAllFake;

        [Tooltip("0보다 크면 Day 설정을 무시하고 모든 특성을 이 강도로 고정한다")]
        [Range(0f, 1f)] [SerializeField] float strengthOverride;

        PaintingGenerator _generator;

        /// <summary>진행 중인 세션. 없으면 null. 상태 조회용이며, 구독은 GameRunner 쪽 이벤트로 할 것.</summary>
        public InspectionSession Session { get; private set; }

        /// <summary>이 런에 등장할 수 있는 감별 특성 전체. 디버그 패널이 "전부 학습" 같은 걸 할 때 쓴다.</summary>
        public IReadOnlyList<TellData> TellPool => tellPool;

        /// <summary>true면 타이머가 멈춘다. 인수인계서를 크게 펼치거나 일시정지할 때 쓴다.</summary>
        public bool Paused { get; set; }

        public bool IsRunning => Session != null && Session.State != SessionState.GameOver;

        // 세션이 새로 만들어져도 구독이 유지되도록, 이벤트를 이쪽에서 한 번 더 노출한다.
        public event Action<Painting> PaintingPresented;
        public event Action<JudgementResult> Judged;
        public event Action<int, LifeLossReason> LifeLost;
        public event Action<TellData> TellLearned;
        public event Action<DayResult> DayCompleted;
        public event Action<bool> GameOver;

        /// <summary>런이 시작될 때. UI가 초기 표시를 세팅하는 시점.</summary>
        public event Action RunStarted;

        void Start()
        {
            if (autoStart) StartRun();
        }

        void Update()
        {
            if (Session == null || Paused) return;

            Session.Tick(Time.deltaTime);
        }

        /// <summary>런을 시작한다. 이미 돌고 있으면 처음부터 다시 시작한다.</summary>
        public void StartRun()
        {
            if (!ValidateData()) return;

            UnhookSession();

            _generator = new PaintingGenerator(
                baseArtworks,
                tellPool,
                useFixedSeed ? seed : (int?)null)
            {
                ForceAllFake = forceAllFake,
                StrengthOverride = strengthOverride > 0f ? strengthOverride : (float?)null,
            };

            Session = new InspectionSession(days, _generator) { InfiniteLives = infiniteLives };
            HookSession();

            RunStarted?.Invoke();

            if (startDay > 1) Session.JumpToDay(startDay);
            else Session.StartNextDay();
        }

        /// <summary>엔딩 화면의 "다시 시작" 버튼용. 인수인계서까지 전부 초기화된다.</summary>
        public void Restart() => StartRun();

        public void Judge(Verdict verdict)
        {
            if (Session == null) return;

            Session.TryJudge(verdict, out _);
        }

        /// <summary>진품 버튼 OnClick용.</summary>
        public void JudgeGenuine() => Judge(Verdict.Genuine);

        /// <summary>가품 버튼 OnClick용.</summary>
        public void JudgeFake() => Judge(Verdict.Fake);

        /// <summary>Day 결산 화면의 "다음 날" 버튼용.</summary>
        public void NextDay()
        {
            if (Session == null || Session.State != SessionState.DayCompleted) return;

            Session.StartNextDay();
        }

        bool ValidateData()
        {
            if (days.Count == 0 || baseArtworks.Count == 0 || tellPool.Count == 0)
            {
                Debug.LogError(
                    "[GameRunner] 데이터가 비어 있다. 상단 메뉴 ArtInspector/기본 데이터 에셋 생성 을 실행한 뒤 " +
                    "인스펙터에 Day/베이스 원화/특성 목록을 채울 것.", this);
                return false;
            }

            days.RemoveAll(d => d == null);
            baseArtworks.RemoveAll(b => b == null);
            tellPool.RemoveAll(t => t == null);

            return days.Count > 0 && baseArtworks.Count > 0 && tellPool.Count > 0;
        }

        void HookSession()
        {
            Session.PaintingPresented += OnPaintingPresented;
            Session.Judged += OnJudged;
            Session.LifeLost += OnLifeLost;
            Session.TellLearned += OnTellLearned;
            Session.DayCompleted += OnDayCompleted;
            Session.GameOver += OnGameOver;
        }

        void UnhookSession()
        {
            if (Session == null) return;

            Session.PaintingPresented -= OnPaintingPresented;
            Session.Judged -= OnJudged;
            Session.LifeLost -= OnLifeLost;
            Session.TellLearned -= OnTellLearned;
            Session.DayCompleted -= OnDayCompleted;
            Session.GameOver -= OnGameOver;
            Session = null;
        }

        void OnPaintingPresented(Painting p) => PaintingPresented?.Invoke(p);
        void OnJudged(JudgementResult r) => Judged?.Invoke(r);
        void OnLifeLost(int remaining, LifeLossReason reason) => LifeLost?.Invoke(remaining, reason);
        void OnTellLearned(TellData t) => TellLearned?.Invoke(t);
        void OnGameOver(bool cleared) => GameOver?.Invoke(cleared);

        void OnDayCompleted(DayResult r)
        {
            DayCompleted?.Invoke(r);

            if (autoAdvanceDay) Session.StartNextDay();
        }

        void OnDestroy() => UnhookSession();
    }
}

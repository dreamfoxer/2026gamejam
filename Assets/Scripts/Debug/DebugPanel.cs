using System.Linq;
using ArtInspector.Core;
using ArtInspector.Data;
using UnityEngine;

namespace ArtInspector.DebugTools
{
    /// <summary>
    /// 밸런싱용 오버레이. <see cref="GameRunner"/>와 같은 GameObject에 붙이고 플레이 중 <b>F1</b>로 연다.
    ///
    /// 기획이 코드를 안 건드리고 혼자 수치를 확인하는 것이 목적이다.
    /// 수치 자체(할당량·제한시간·강도 범위)는 DayConfig 에셋에서 인스펙터로 바꾸고,
    /// 여기서는 "그 수치를 빨리 겪어보기 위한" 조작만 제공한다.
    ///
    /// IMGUI라 빌드에서도 뜬다. 제출 빌드에서는 컴포넌트를 꺼둘 것.
    /// </summary>
    [RequireComponent(typeof(GameRunner))]
    public class DebugPanel : MonoBehaviour
    {
        [SerializeField] KeyCode toggleKey = KeyCode.F1;
        [SerializeField] bool openOnStart;

        GameRunner _runner;
        bool _open;
        Rect _window = new Rect(16, 16, 320, 0);
        Vector2 _tellScroll;

        void Awake()
        {
            _runner = GetComponent<GameRunner>();
            _open = openOnStart;
        }

        void Update()
        {
            if (Input.GetKeyDown(toggleKey)) _open = !_open;
        }

        void OnGUI()
        {
            if (!_open) return;

            _window = GUILayout.Window(GetInstanceID(), _window, DrawWindow, "디버그 패널 (F1)");
        }

        void DrawWindow(int id)
        {
            var session = _runner.Session;

            if (session == null)
            {
                GUILayout.Label("세션이 없다.");
                if (GUILayout.Button("런 시작")) _runner.StartRun();
                GUI.DragWindow();
                return;
            }

            DrawStatus(session);
            GUILayout.Space(6);
            DrawProgressControls(session);
            GUILayout.Space(6);
            DrawTellControls(session);

            GUI.DragWindow();
        }

        void DrawStatus(InspectionSession session)
        {
            var day = session.CurrentDay;

            GUILayout.Label(day == null
                ? $"상태 {session.State}"
                : $"Day {day.dayNumber} — {session.InspectedThisDay}/{session.DayQuota}장 · " +
                  $"{session.TimeRemaining:F0}초 · 목숨 {session.Lives}");

            if (day != null)
                GUILayout.Label($"장당 허용 {day.SecondsPerPainting:F1}초 · 가품 {day.FakeCount}/{day.quota} · " +
                                $"강도 {day.tellStrengthRange.x:F1}~{day.tellStrengthRange.y:F1}");

            var painting = session.CurrentPainting;
            if (painting != null)
                GUILayout.Label(painting.IsGenuine
                    ? "정답: 진품"
                    : $"정답: 가품 — {string.Join(", ", painting.Tells.Select(t => $"{t.tell.DisplayName} {t.strength:F2}"))}");
        }

        void DrawProgressControls(InspectionSession session)
        {
            bool infinite = GUILayout.Toggle(session.InfiniteLives, "목숨 무한");
            if (infinite != session.InfiniteLives) session.InfiniteLives = infinite;

            _runner.Paused = GUILayout.Toggle(_runner.Paused, "타이머 정지");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("남은 시간 3초")) session.SetTimeRemaining(3f);
            if (GUILayout.Button("시간 초과")) session.SetTimeRemaining(0f);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Day 점프", GUILayout.Width(60));
            for (int dayNumber = 1; dayNumber <= 7; dayNumber++)
            {
                if (!GUILayout.Button(dayNumber.ToString())) continue;

                // 없는 Day를 눌러도 예외로 죽지 않게 존재 여부를 먼저 본다.
                if (session.State != SessionState.GameOver) TryJump(session, dayNumber);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (session.State == SessionState.DayCompleted && GUILayout.Button("다음 Day")) _runner.NextDay();
            if (GUILayout.Button("런 재시작")) _runner.Restart();
            GUILayout.EndHorizontal();
        }

        static void TryJump(InspectionSession session, int dayNumber)
        {
            try
            {
                session.JumpToDay(dayNumber);
            }
            catch (System.ArgumentOutOfRangeException)
            {
                Debug.LogWarning($"[DebugPanel] Day {dayNumber} 설정이 없다.");
            }
        }

        void DrawTellControls(InspectionSession session)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"인수인계서 {session.KnownTells.Count}개");

            // 후반 UI 검증용. 특성이 20개 넘게 쌓였을 때 스크롤이 견디는지 여기서 바로 확인한다.
            if (GUILayout.Button("전부 학습", GUILayout.Width(70)))
            {
                foreach (var tell in _runner.TellPool) session.TeachTell(tell);
            }
            GUILayout.EndHorizontal();

            _tellScroll = GUILayout.BeginScrollView(_tellScroll, GUILayout.Height(72));
            foreach (var tell in session.KnownTells)
                GUILayout.Label($"· {tell.DisplayName}");
            GUILayout.EndScrollView();
        }
    }
}

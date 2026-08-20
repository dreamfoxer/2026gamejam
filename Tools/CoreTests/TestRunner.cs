using System;
using System.Collections.Generic;

namespace ArtInspector.CoreTests
{
    /// <summary>
    /// 의존성 없는 초소형 테스트 러너. NuGet 없이 dotnet run 만으로 돌아가는 게 목적이다.
    /// 실패가 하나라도 있으면 종료 코드 1 — CI에 그대로 걸 수 있다.
    /// </summary>
    public static class TestRunner
    {
        static readonly List<(string Name, Action Body)> Tests = new List<(string, Action)>();

        public static void Add(string name, Action body) => Tests.Add((name, body));

        public static int RunAll()
        {
            int passed = 0;
            var failures = new List<string>();

            foreach (var (name, body) in Tests)
            {
                try
                {
                    body();
                    passed++;
                    Console.WriteLine($"  PASS  {name}");
                }
                catch (Exception e)
                {
                    failures.Add($"{name}: {e.Message}");
                    Console.WriteLine($"  FAIL  {name}");
                    Console.WriteLine($"        {e.Message}");
                }
            }

            Console.WriteLine();
            Console.WriteLine($"{passed}/{Tests.Count} 통과");

            if (failures.Count == 0) return 0;

            Console.WriteLine();
            Console.WriteLine("실패:");
            foreach (var f in failures) Console.WriteLine($"  - {f}");
            return 1;
        }
    }

    public static class Assert
    {
        public static void True(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        public static void False(bool condition, string message) => True(!condition, message);

        public static void Equal<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception($"{message} — 기대 {expected}, 실제 {actual}");
        }

        public static void InRange(float value, float min, float max, string message)
        {
            if (value < min || value > max)
                throw new Exception($"{message} — {value}가 [{min}, {max}] 밖");
        }

        public static void Throws<T>(Action action, string message) where T : Exception
        {
            try
            {
                action();
            }
            catch (T)
            {
                return;
            }
            catch (Exception e)
            {
                throw new Exception($"{message} — {typeof(T).Name} 대신 {e.GetType().Name}");
            }

            throw new Exception($"{message} — 예외가 발생하지 않았다");
        }
    }
}

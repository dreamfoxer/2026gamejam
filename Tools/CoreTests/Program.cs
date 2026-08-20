using System;

namespace ArtInspector.CoreTests
{
    static class Program
    {
        static int Main()
        {
            Console.WriteLine("미술관 검수관 — 코어 규칙 테스트");
            Console.WriteLine();

            SessionTests.Register();
            GeneratorTests.Register();

            return TestRunner.RunAll();
        }
    }
}

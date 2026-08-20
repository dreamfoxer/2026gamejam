using System;

// Unity 없이 컴파일하기 위한 최소 대역. 게임 로직은 여기에 의존하지 않는다 —
// Data 스크립트가 ScriptableObject를 상속하고 Mathf/Vector를 쓰기 때문에 그 부분만 채운다.
// 동작은 Unity 구현과 같아야 한다. 다르면 테스트가 거짓말을 하게 된다.
namespace UnityEngine
{
    public class Object
    {
        public string name = "";
        public override string ToString() => name;
    }

    public class ScriptableObject : Object
    {
        // Unity와 같은 시그니처를 유지한다(new() 제약 없음). 그래야 게임 코드가 그대로 컴파일된다.
        public static T CreateInstance<T>() where T : ScriptableObject
        {
            var instance = (T)Activator.CreateInstance(typeof(T));
            instance.name = typeof(T).Name;
            return instance;
        }
    }

    public class Sprite : Object { }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public struct Vector2Int
    {
        public int x, y;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
    }

    public static class Mathf
    {
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static int RoundToInt(float v) => (int)Math.Round(v, MidpointRounding.ToEven);
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class CreateAssetMenuAttribute : Attribute
    {
        public string fileName;
        public string menuName;
        public int order;
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TooltipAttribute : Attribute
    {
        public TooltipAttribute(string tooltip) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TextAreaAttribute : Attribute
    {
        public TextAreaAttribute() { }
        public TextAreaAttribute(int minLines, int maxLines) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class HeaderAttribute : Attribute
    {
        public HeaderAttribute(string header) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class MinAttribute : Attribute
    {
        public MinAttribute(float min) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class RangeAttribute : Attribute
    {
        public RangeAttribute(float min, float max) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField : Attribute { }
}

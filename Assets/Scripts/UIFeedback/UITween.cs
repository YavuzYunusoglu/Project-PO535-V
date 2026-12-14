using UnityEngine;

namespace UIFeedback
{
    public static class UITween
    {
        public static float OutCubic(float t)
        {
            t = 1f - t;
            return 1f - t * t * t;
        }

        public static float InCubic(float t)
        {
            return t * t * t;
        }

        public static float InOutCubic(float t)
        {
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        public static float OutBack(float t, float overshoot = 1.70158f)
        {
            var c3 = overshoot + 1f;
            t -= 1f;
            return 1f + c3 * t * t * t + overshoot * t * t;
        }

        public static float Damp(float speed, float deltaTime)
        {
            return 1f - Mathf.Exp(-speed * deltaTime);
        }

        public static float DeltaTime => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
    }

    public struct Spring
    {
        public float value;
        public float velocity;

        public void Step(float target, float stiffness, float damping, float deltaTime)
        {
            var force = (target - value) * stiffness - velocity * damping;
            velocity += force * deltaTime;
            value += velocity * deltaTime;
        }
    }
}

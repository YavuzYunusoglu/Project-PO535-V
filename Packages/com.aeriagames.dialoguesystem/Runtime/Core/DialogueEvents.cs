using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace DialogueSystem
{
    // Marks a method as a dialogue event handler, like binding it to a Button's OnClick from code.
    // Allowed signatures: void M(), void M(DialogueEventContext), IEnumerator M(), IEnumerator M(DialogueEventContext).
    // Instance methods are called on every active component of that type in the loaded scenes.
    // A coroutine handler pauses a waiting event until it finishes.
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public class DialogueEventAttribute : Attribute
    {
        public string Key { get; }
        public DialogueEventAttribute(string key) => Key = key;
    }

    // Marks a string field as a dialogue event key. The editor shows a dropdown of known keys.
    public class DialogueEventKeyAttribute : PropertyAttribute { }

    // Event handlers registered from code or found by [DialogueEvent].
    public static class DialogueEvents
    {
        private static readonly Dictionary<string, List<Action<DialogueEventContext>>> handlers = new();
        private static Dictionary<string, List<MethodInfo>> attributeMethods;

        //------------- Registration -------------\\
        public static void Register(string key, Action<DialogueEventContext> handler)
        {
            if (string.IsNullOrEmpty(key) || handler == null) return;
            if (!handlers.TryGetValue(key, out var list))
                handlers[key] = list = new List<Action<DialogueEventContext>>();
            list.Add(handler);
        }

        public static void Unregister(string key, Action<DialogueEventContext> handler)
        {
            if (key != null && handlers.TryGetValue(key, out var list))
                list.Remove(handler);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => handlers.Clear();

        //------------- Invoke -------------\\
        // Calls code handlers and [DialogueEvent] methods. Coroutines run on the host.
        public static void Invoke(DialogueEventContext context, MonoBehaviour coroutineHost)
        {
            if (context == null || string.IsNullOrEmpty(context.Key)) return;

            if (handlers.TryGetValue(context.Key, out var list))
            {
                foreach (var handler in list.ToArray())
                {
                    try { handler(context); }
                    catch (Exception e) { Debug.LogException(e); }
                }
            }

            foreach (var method in GetAttributeMethods(context.Key))
            {
                if (method.IsStatic)
                {
                    Call(method, null, context, coroutineHost);
                    continue;
                }
                foreach (var target in UnityEngine.Object.FindObjectsByType(method.DeclaringType, FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (target is Behaviour behaviour && !behaviour.isActiveAndEnabled) continue;
                    Call(method, target, context, coroutineHost);
                }
            }
        }

        private static void Call(MethodInfo method, object target, DialogueEventContext context, MonoBehaviour coroutineHost)
        {
            object result;
            try
            {
                result = method.Invoke(target, method.GetParameters().Length == 1 ? new object[] { context } : null);
            }
            catch (TargetInvocationException e)
            {
                Debug.LogException(e.InnerException ?? e);
                return;
            }

            if (result is not IEnumerator routine) return;
            // The coroutine runs on its own component when possible, so it stops with that object.
            var host = target as MonoBehaviour ?? coroutineHost;
            if (host == null || !host.isActiveAndEnabled)
            {
                Debug.LogWarning($"[Dialogue] Can't run coroutine event '{context.Key}' ({method.DeclaringType?.Name}.{method.Name}): no active host.");
                return;
            }
            host.StartCoroutine(RunHeld(routine, context.Hold()));
        }

        private static IEnumerator RunHeld(IEnumerator routine, DialogueEventHold hold)
        {
            try
            {
                yield return routine;
            }
            finally
            {
                hold.Release();
            }
        }

        //------------- Attribute Scan -------------\\
        public static IEnumerable<MethodInfo> GetAttributeMethods(string key)
        {
            attributeMethods ??= ScanAttributeMethods();
            return attributeMethods.TryGetValue(key, out var list) ? list : Enumerable.Empty<MethodInfo>();
        }

        private static Dictionary<string, List<MethodInfo>> ScanAttributeMethods()
        {
            var result = new Dictionary<string, List<MethodInfo>>();
            var runtimeName = typeof(DialogueEventAttribute).Assembly.GetName().Name;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                // Only assemblies that can see the attribute.
                if (assembly.GetName().Name != runtimeName && assembly.GetReferencedAssemblies().All(a => a.Name != runtimeName)) continue;

                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }

                foreach (var type in types)
                {
                    foreach (var method in type.GetMethods(flags))
                    {
                        var attributes = method.GetCustomAttributes<DialogueEventAttribute>(false).ToArray();
                        if (attributes.Length == 0) continue;
                        if (!IsValidHandler(method, out var error))
                        {
                            Debug.LogWarning($"[Dialogue] [DialogueEvent] on {type.Name}.{method.Name} is ignored: {error}");
                            continue;
                        }
                        foreach (var attribute in attributes)
                        {
                            if (string.IsNullOrEmpty(attribute.Key)) continue;
                            if (!result.TryGetValue(attribute.Key, out var list))
                                result[attribute.Key] = list = new List<MethodInfo>();
                            list.Add(method);
                        }
                    }
                }
            }
            return result;
        }

        public static bool IsValidHandler(MethodInfo method, out string error)
        {
            var parameters = method.GetParameters();
            if (parameters.Length > 1 || (parameters.Length == 1 && parameters[0].ParameterType != typeof(DialogueEventContext)))
            {
                error = "parameters must be empty or a single DialogueEventContext.";
                return false;
            }
            if (method.ReturnType != typeof(void) && method.ReturnType != typeof(IEnumerator))
            {
                error = "return type must be void or IEnumerator.";
                return false;
            }
            if (!method.IsStatic && !typeof(UnityEngine.Object).IsAssignableFrom(method.DeclaringType))
            {
                error = "instance methods must be on a MonoBehaviour (or make the method static).";
                return false;
            }
            if (method.ContainsGenericParameters)
            {
                error = "generic methods are not supported.";
                return false;
            }
            error = null;
            return true;
        }
    }
}

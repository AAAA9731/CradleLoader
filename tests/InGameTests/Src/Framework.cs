using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CLTest
{
    /// <summary>Which stage a test runs in: Startup runs automatically on the title screen; World runs after the player enters the game world (loaded save or new game).</summary>
    public enum Stage
    {
        Startup,
        World,
    }

    /// <summary>Marks a static method as a test. The method returns void or IEnumerator (a coroutine; yield null waits one game frame, and another IEnumerator can be yielded).</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute
    {
        public TestAttribute(Stage stage, string name)
        {
            Stage = stage;
            Name = name;
        }

        public Stage Stage { get; }

        public string Name { get; }

        /// <summary>Order within a stage; smaller runs first, ties are ordered by name.</summary>
        public int Order { get; set; }

        /// <summary>Timeout in game frames; a coroutine running longer than this fails.</summary>
        public int TimeoutFrames { get; set; } = 1800;
    }

    /// <summary>Assertion failure.</summary>
    public sealed class TestFailure : Exception
    {
        public TestFailure(string message) : base(message) { }
    }

    /// <summary>A precondition is not met; the test is skipped (not counted as a failure).</summary>
    public sealed class TestSkipped : Exception
    {
        public TestSkipped(string message) : base(message) { }
    }

    public enum Outcome
    {
        Pass,
        Fail,
        Skip,
    }

    public sealed class TestResult
    {
        public Stage Stage;
        public string Name;
        public Outcome Outcome;
        public string Message;
        public int Frames;
    }

    public static class Check
    {
        public static void True(bool condition, string what)
        {
            if (!condition)
            {
                throw new TestFailure(what);
            }
        }

        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new TestFailure($"{what}: expected <{expected}>, got <{actual}>");
            }
        }

        public static T NotNull<T>(T value, string what) where T : class
        {
            if (value == null)
            {
                throw new TestFailure(what + " is null");
            }

            return value;
        }

        public static void Contains(string text, string part, string what)
        {
            if (text == null || text.IndexOf(part, StringComparison.Ordinal) < 0)
            {
                throw new TestFailure($"{what}: <{text ?? "null"}> does not contain <{part}>");
            }
        }

        public static void Throws<TException>(Action action, string what) where TException : Exception
        {
            try
            {
                action();
            }
            catch (TException)
            {
                return;
            }
            catch (Exception ex)
            {
                throw new TestFailure($"{what}: expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message}");
            }

            throw new TestFailure($"{what}: expected {typeof(TException).Name}, nothing was thrown");
        }

        public static void Skip(string reason) => throw new TestSkipped(reason);
    }

    public static class Wait
    {
        public static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        /// <summary>Waits until the condition holds; fails if it still does not after <paramref name="maxFrames"/> frames (or skips when <paramref name="skipOnTimeout"/>).</summary>
        public static IEnumerator Until(Func<bool> condition, int maxFrames, string what, bool skipOnTimeout = false)
        {
            for (int i = 0; i < maxFrames; i++)
            {
                if (condition())
                {
                    yield break;
                }

                yield return null;
            }

            if (condition())
            {
                yield break;
            }

            if (skipOnTimeout)
            {
                throw new TestSkipped("timed out waiting for: " + what);
            }

            throw new TestFailure("timed out waiting for: " + what);
        }
    }

    /// <summary>Finds all tests of a stage and runs them one at a time (each finishes before the next), passing results to a callback.</summary>
    internal sealed class TestRunner
    {
        sealed class TestCase
        {
            public MethodInfo Method;
            public TestAttribute Attribute;
        }

        readonly List<TestCase> cases;

        internal TestRunner(Assembly assembly)
        {
            cases = assembly.GetTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                .Select(m => new TestCase { Method = m, Attribute = m.GetCustomAttribute<TestAttribute>() })
                .Where(c => c.Attribute != null)
                .OrderBy(c => c.Attribute.Order)
                .ThenBy(c => c.Attribute.Name, StringComparer.Ordinal)
                .ToList();
        }

        internal int CountOf(Stage stage) => cases.Count(c => c.Attribute.Stage == stage);

        /// <summary>Name of the test currently running; null when none.</summary>
        internal string Current { get; private set; }

        internal IEnumerator Run(Stage stage, Action<TestResult> report)
        {
            foreach (TestCase test in cases.Where(c => c.Attribute.Stage == stage))
            {
                Current = test.Attribute.Name;
                var result = new TestResult { Stage = stage, Name = test.Attribute.Name };
                IEnumerator body = RunOne(test, result);
                while (body.MoveNext())
                {
                    yield return body.Current;
                }

                Current = null;
                report(result);
            }
        }

        static IEnumerator RunOne(TestCase test, TestResult result)
        {
            object returned;
            try
            {
                returned = test.Method.Invoke(null, null);
            }
            catch (TargetInvocationException ex)
            {
                Record(result, ex.InnerException ?? ex);
                yield break;
            }

            var stack = new Stack<IEnumerator>();
            if (returned is IEnumerator coroutine)
            {
                stack.Push(coroutine);
            }

            while (stack.Count > 0)
            {
                bool moved;
                try
                {
                    moved = stack.Peek().MoveNext();
                }
                catch (Exception ex)
                {
                    DisposeAll(stack);
                    Record(result, ex);
                    yield break;
                }

                if (!moved)
                {
                    stack.Pop();
                    continue;
                }

                if (stack.Peek().Current is IEnumerator nested)
                {
                    stack.Push(nested);
                    continue;
                }

                if (++result.Frames > test.Attribute.TimeoutFrames)
                {
                    DisposeAll(stack);
                    result.Outcome = Outcome.Fail;
                    result.Message = $"timed out after {test.Attribute.TimeoutFrames} frames";
                    yield break;
                }

                // Each step waits at least one game frame (vanilla logic frame IN.totalframe advances). With vsync on, vanilla logic runs in FixedUpdate,
                // so on high-refresh displays there are more render frames than logic frames, and counting render frames would make frame-based waits and timeouts expire early.
                int frame = XX.IN.totalframe;
                do
                {
                    yield return null;
                }
                while (XX.IN.totalframe == frame);
            }

            result.Outcome = Outcome.Pass;
        }

        static void Record(TestResult result, Exception ex)
        {
            switch (ex)
            {
                case TestSkipped skipped:
                    result.Outcome = Outcome.Skip;
                    result.Message = skipped.Message;
                    break;
                case TestFailure failure:
                    result.Outcome = Outcome.Fail;
                    result.Message = failure.Message;
                    break;
                default:
                    result.Outcome = Outcome.Fail;
                    result.Message = ex.ToString();
                    break;
            }
        }

        /// <summary>When giving up midway, lets the finally blocks of every coroutine level run (that is where game state is restored).</summary>
        static void DisposeAll(Stack<IEnumerator> stack)
        {
            while (stack.Count > 0)
            {
                try
                {
                    (stack.Pop() as IDisposable)?.Dispose();
                }
                catch
                {
                    // Cleanup failures are ignored.
                }
            }
        }
    }
}

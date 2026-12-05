using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CLTest
{
    /// <summary>测试在哪个阶段跑：Startup 在标题画面自动跑；World 等玩家进入游戏世界（读档或新游戏）后跑。</summary>
    public enum Stage
    {
        Startup,
        World,
    }

    /// <summary>标在静态方法上即为一条测试。方法返回 void 或 IEnumerator（协程，yield null 等一个游戏帧，可 yield 另一个 IEnumerator）。</summary>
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

        /// <summary>同阶段内的顺序，小的先跑；相同时按名字。</summary>
        public int Order { get; set; }

        /// <summary>超时帧数（游戏帧）；协程跑超过这么多帧算失败。</summary>
        public int TimeoutFrames { get; set; } = 1800;
    }

    /// <summary>断言失败。</summary>
    public sealed class TestFailure : Exception
    {
        public TestFailure(string message) : base(message) { }
    }

    /// <summary>前提不满足，跳过（不算失败）。</summary>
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

        /// <summary>等到条件成立；超过 <paramref name="maxFrames"/> 帧仍不成立时失败（或 <paramref name="skipOnTimeout"/> 时跳过）。</summary>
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

    /// <summary>按阶段找出全部测试，逐条跑（一条跑完再下一条），结果交给回调。</summary>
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

        /// <summary>当前正在跑的测试名；没有时为 null。</summary>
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

                // 每一步至少等一个游戏帧（原版逻辑帧 IN.totalframe 前进）。开了垂直同步时原版逻辑在 FixedUpdate 里跑，
                // 高刷新率显示器上渲染帧比逻辑帧多，只数渲染帧会让按帧写的等待和超时提前到期。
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

        /// <summary>中途放弃时让各层协程的 finally 跑掉（恢复游戏状态的代码在那里）。</summary>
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
                    // 清理失败不再追究。
                }
            }
        }
    }
}

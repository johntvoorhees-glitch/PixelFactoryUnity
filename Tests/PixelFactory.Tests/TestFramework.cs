using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace PixelFactory.Tests
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class TestClassAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestMethodAttribute : Attribute { }

    public sealed class AssertionException : Exception
    {
        public AssertionException(string message) : base(message) { }
    }

    public static class Assert
    {
        public static void IsTrue(bool condition, string message = null)
        {
            if (!condition)
            {
                throw new AssertionException(message ?? "Expected condition to be true, but was false.");
            }
        }

        public static void IsFalse(bool condition, string message = null)
        {
            if (condition)
            {
                throw new AssertionException(message ?? "Expected condition to be false, but was true.");
            }
        }

        public static void IsNull(object value, string message = null)
        {
            if (value != null)
            {
                throw new AssertionException(message ?? $"Expected null, but got '{value}'.");
            }
        }

        public static void IsNotNull(object value, string message = null)
        {
            if (value == null)
            {
                throw new AssertionException(message ?? "Expected non-null value, but got null.");
            }
        }

        public static void AreEqual<T>(T expected, T actual, string message = null)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                string detail = $"Expected <{Format(expected)}>, Actual <{Format(actual)}>.";
                throw new AssertionException(string.IsNullOrEmpty(message) ? detail : message + " " + detail);
            }
        }

        public static void AreNotEqual<T>(T notExpected, T actual, string message = null)
        {
            if (EqualityComparer<T>.Default.Equals(notExpected, actual))
            {
                string detail = $"Expected value different from <{Format(notExpected)}>, but got <{Format(actual)}>.";
                throw new AssertionException(string.IsNullOrEmpty(message) ? detail : message + " " + detail);
            }
        }

        public static void Approximately(float expected, float actual, float tolerance = 1e-4f, string message = null)
        {
            if (Math.Abs(expected - actual) > tolerance)
            {
                string detail = $"Expected <{expected}> +/- {tolerance}, Actual <{actual}>.";
                throw new AssertionException(string.IsNullOrEmpty(message) ? detail : message + " " + detail);
            }
        }

        public static void Approximately(double expected, double actual, double tolerance = 1e-4, string message = null)
        {
            if (Math.Abs(expected - actual) > tolerance)
            {
                string detail = $"Expected <{expected}> +/- {tolerance}, Actual <{actual}>.";
                throw new AssertionException(string.IsNullOrEmpty(message) ? detail : message + " " + detail);
            }
        }

        public static void IsGreater(double actual, double threshold, string message = null)
        {
            if (!(actual > threshold))
            {
                string detail = $"Expected <{actual}> to be strictly greater than <{threshold}>.";
                throw new AssertionException(string.IsNullOrEmpty(message) ? detail : message + " " + detail);
            }
        }

        public static void IsGreaterOrEqual(double actual, double threshold, string message = null)
        {
            if (!(actual >= threshold))
            {
                string detail = $"Expected <{actual}> to be >= <{threshold}>.";
                throw new AssertionException(string.IsNullOrEmpty(message) ? detail : message + " " + detail);
            }
        }

        public static void IsLess(double actual, double threshold, string message = null)
        {
            if (!(actual < threshold))
            {
                string detail = $"Expected <{actual}> to be strictly less than <{threshold}>.";
                throw new AssertionException(string.IsNullOrEmpty(message) ? detail : message + " " + detail);
            }
        }

        public static void IsLessOrEqual(double actual, double threshold, string message = null)
        {
            if (!(actual <= threshold))
            {
                string detail = $"Expected <{actual}> to be <= <{threshold}>.";
                throw new AssertionException(string.IsNullOrEmpty(message) ? detail : message + " " + detail);
            }
        }

        public static void Contains<T>(IEnumerable<T> collection, T expectedItem, string message = null)
        {
            IsNotNull(collection, "Collection was null.");
            foreach (T item in collection)
            {
                if (EqualityComparer<T>.Default.Equals(item, expectedItem))
                {
                    return;
                }
            }
            string detail = $"Expected collection to contain <{Format(expectedItem)}>.";
            throw new AssertionException(string.IsNullOrEmpty(message) ? detail : message + " " + detail);
        }

        public static void Throws<TException>(Action action, string message = null) where TException : Exception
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
                throw new AssertionException(
                    (message != null ? message + " " : string.Empty) +
                    $"Expected exception <{typeof(TException).Name}>, but caught <{ex.GetType().Name}>: {ex.Message}");
            }

            throw new AssertionException(
                (message != null ? message + " " : string.Empty) +
                $"Expected exception <{typeof(TException).Name}>, but no exception was thrown.");
        }

        private static string Format(object obj)
        {
            return obj == null ? "<null>" : obj.ToString();
        }
    }

    public static class Program
    {
        public static int Main(string[] args)
        {
            Console.WriteLine("======================================================================");
            Console.WriteLine("  PixelFactoryUnity Automated QA Test Suite (.NET 8 / C# 9.0)");
            Console.WriteLine("======================================================================");

            var totalTimer = Stopwatch.StartNew();
            int totalPassed = 0;
            int totalFailed = 0;
            var failures = new List<string>();

            Assembly assembly = Assembly.GetExecutingAssembly();
            var testClasses = new List<Type>();
            foreach (Type type in assembly.GetTypes())
            {
                if (type.GetCustomAttribute<TestClassAttribute>() != null)
                {
                    testClasses.Add(type);
                }
            }
            testClasses.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

            foreach (Type testClass in testClasses)
            {
                var methods = new List<MethodInfo>();
                foreach (MethodInfo method in testClass.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
                {
                    if (method.GetCustomAttribute<TestMethodAttribute>() != null)
                    {
                        methods.Add(method);
                    }
                }
                methods.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

                Console.WriteLine();
                Console.WriteLine($"[{testClass.Name}] ({methods.Count} tests)");

                foreach (MethodInfo method in methods)
                {
                    var sw = Stopwatch.StartNew();
                    try
                    {
                        object instance = method.IsStatic ? null : Activator.CreateInstance(testClass);
                        method.Invoke(instance, null);
                        sw.Stop();
                        totalPassed++;
                        Console.WriteLine($"  PASS  {method.Name} ({sw.ElapsedMilliseconds} ms)");
                    }
                    catch (TargetInvocationException tie) when (tie.InnerException != null)
                    {
                        sw.Stop();
                        totalFailed++;
                        Exception inner = tie.InnerException;
                        Console.WriteLine($"  FAIL  {method.Name} ({sw.ElapsedMilliseconds} ms)");
                        Console.WriteLine($"        {inner.GetType().Name}: {inner.Message}");
                        failures.Add($"{testClass.Name}.{method.Name}: {inner.GetType().Name}: {inner.Message}\n{inner.StackTrace}");
                    }
                    catch (Exception ex)
                    {
                        sw.Stop();
                        totalFailed++;
                        Console.WriteLine($"  FAIL  {method.Name} ({sw.ElapsedMilliseconds} ms)");
                        Console.WriteLine($"        {ex.GetType().Name}: {ex.Message}");
                        failures.Add($"{testClass.Name}.{method.Name}: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                    }
                }
            }

            totalTimer.Stop();
            Console.WriteLine();
            Console.WriteLine("======================================================================");
            Console.WriteLine($"  TOTAL: {totalPassed + totalFailed} | PASSED: {totalPassed} | FAILED: {totalFailed} | TIME: {totalTimer.ElapsedMilliseconds} ms");
            Console.WriteLine("======================================================================");

            if (failures.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("FAILURE DETAILS:");
                foreach (string f in failures)
                {
                    Console.WriteLine("----------------------------------------------------------------------");
                    Console.WriteLine(f);
                }
                return 1;
            }

            return 0;
        }
    }
}

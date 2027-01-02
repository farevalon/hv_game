#nullable enable

using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using NUnit.Framework;

namespace HvGame.UnityXr.Tests
{
    /// <summary>
    /// One object of the Unity game and its original of version 3, which get the same calls with the same input; after each the results and
    /// everything they show must be equal. Input is given in version 3's types. Nothing here knows an expected value.
    /// </summary>
    internal sealed class Twin
    {
        private const BindingFlags Shown = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        // Only says whether to draw again: ours also counts the van's text, which changes with the title anyway.
        private const string NotShown = "TaskPanelView.Key";

        private readonly object _ours, _theirs;
        private readonly string _name;
        private int _calls;

        private Twin(object ours, object theirs)
        {
            (_ours, _theirs) = (ours, theirs);
            _name = theirs.GetType().Name;
        }

        /// <summary>A new pair of the class <typeparamref name="T"/> of version 3.</summary>
        public static Twin Of<T>(params object[] arguments) where T : notnull
        {
            var ours = TypeOf(typeof(T));
            var constructor = ours.GetConstructors().Single(c => c.GetParameters().Length == arguments.Length);
            return new Twin(constructor.Invoke(constructor.GetParameters().Select((p, i) => Ours(arguments[i], p.ParameterType)).ToArray()),
                Activator.CreateInstance(typeof(T), arguments)!);
        }

        /// <summary>The Unity game's type of the same name.</summary>
        public static Type TypeOf(Type theirs) =>
            typeof(HvGame.Game.UiFlow).Assembly.GetType($"HvGame.Game.{theirs.Name}") ?? throw new AssertionException($"{theirs.Name} has no twin");

        /// <summary>Calls <paramref name="method"/> on both, compares the results and what both show then, and returns version 3's result.</summary>
        public object? Do(string method, params object?[] arguments)
        {
            _calls++;
            var (ours, theirs) = (Call(_ours.GetType(), _ours, method, arguments, true), Call(_theirs.GetType(), _theirs, method, arguments, false));
            Same(ours, theirs, $"{_name}.{method}, call {_calls}");
            foreach (var property in _theirs.GetType().GetProperties(Shown).Where(p => p.GetIndexParameters().Length == 0))
            {
                Same(Member(_ours, property.Name), property.GetValue(_theirs), $"{_name}.{property.Name} after {method}, call {_calls}");
            }
            return theirs;
        }

        /// <summary>What version 3's object shows as <paramref name="property"/>.</summary>
        public T Theirs<T>(string property) => (T)Member(_theirs, property)!;

        /// <summary>Sets a property of both.</summary>
        public void Set(string property, object? value)
        {
            var (ours, theirs) = (_ours.GetType().GetProperty(property)!, _theirs.GetType().GetProperty(property)!);
            ours.SetValue(_ours, Ours(value, ours.PropertyType));
            theirs.SetValue(_theirs, value);
            Same(ours.GetValue(_ours), theirs.GetValue(_theirs), $"{_name}.{property}");
        }

        /// <summary>Calls the static method of <typeparamref name="T"/> and of its twin.</summary>
        public static object? Static<T>(string method, params object?[] arguments) => Static(typeof(T), method, arguments);

        /// <summary>The same for a static class.</summary>
        public static object? Static(Type type, string method, params object?[] arguments)
        {
            var theirs = Call(type, null, method, arguments, false);
            Same(Call(TypeOf(type), null, method, arguments, true), theirs, $"{type.Name}.{method}({string.Join(", ", arguments)})");
            return theirs;
        }

        private static object? Call(Type type, object? on, string method, object?[] arguments, bool ours)
        {
            var found = type.GetMethods(Shown | BindingFlags.FlattenHierarchy).Where(m => m.Name == method && m.GetParameters().Length >= arguments.Length
                && m.GetParameters().Skip(arguments.Length).All(p => p.HasDefaultValue)).OrderBy(m => m.GetParameters().Length).ToList();
            Assert.That(found, Is.Not.Empty, $"{type} has no {method}");
            var parameters = found[0].GetParameters();
            var all = parameters.Select((p, i) => i >= arguments.Length ? p.DefaultValue
                : ours ? Ours(arguments[i], p.ParameterType) : arguments[i]).ToArray();
            try
            {
                return found[0].Invoke(on, all);
            }
            catch (TargetInvocationException e)
            {
                ExceptionDispatchInfo.Capture(e.InnerException!).Throw();
                throw;
            }
        }

        private static object? Member(object on, string name)
        {
            var type = on.GetType();
            var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            return property != null ? property.GetValue(on)
                : (type.GetField(name) ?? throw new AssertionException($"{type.Name} has no {name}")).GetValue(on);
        }

        /// <summary>The value of version 3 as the Unity game's <paramref name="type"/>: an enum by name, a struct by the names of its members.</summary>
        public static object? Ours(object? theirs, Type type)
        {
            type = type.IsByRef ? type.GetElementType()! : Nullable.GetUnderlyingType(type) ?? type;
            if (theirs == null || type.IsInstanceOfType(theirs))
            {
                return theirs;
            }
            if (type.IsEnum)
            {
                return Enum.Parse(type, theirs.ToString()!);
            }
            if (theirs is IConvertible)
            {
                return Convert.ChangeType(theirs, type); // an int for a double
            }
            if (type.IsArray)
            {
                var all = ((IEnumerable)theirs).Cast<object>().ToArray();
                var array = Array.CreateInstance(type.GetElementType()!, all.Length);
                for (var i = 0; i < all.Length; i++)
                {
                    array.SetValue(Ours(all[i], type.GetElementType()!), i);
                }
                return array;
            }
            var constructor = type.GetConstructors().FirstOrDefault(c => c.GetParameters().Length > 0);
            if (constructor != null)
            {
                return constructor.Invoke(constructor.GetParameters()
                    .Select(p => Ours(Member(theirs, char.ToUpperInvariant(p.Name![0]) + p.Name[1..]), p.ParameterType)).ToArray());
            }
            var made = Activator.CreateInstance(type)!;
            foreach (var property in type.GetProperties())
            {
                property.SetValue(made, Ours(Member(theirs, property.Name), property.PropertyType));
            }
            return made;
        }

        /// <summary>Equal in all they show; numbers to the last digits, as both calculate the same.</summary>
        public static void Same(object? ours, object? theirs, string where)
        {
            if (ours == null || theirs == null)
            {
                Assert.That(ours, theirs == null ? Is.Null : Is.Not.Null, where);
                return;
            }
            switch (theirs)
            {
                case string or bool or int or long or char:
                    Assert.That(ours, Is.EqualTo(theirs), where);
                    break;
                case double or float:
                    Assert.That(Convert.ToDouble(ours), Is.EqualTo(Convert.ToDouble(theirs)).Within(1e-12), where);
                    break;
                case Enum:
                    Assert.That(ours.ToString(), Is.EqualTo(theirs.ToString()), where);
                    break;
                case ITuple their:
                    var our = (ITuple)ours;
                    Assert.That(our.Length, Is.EqualTo(their.Length), where);
                    for (var i = 0; i < their.Length; i++)
                    {
                        Same(our[i], their[i], $"{where}, item {i + 1}");
                    }
                    break;
                case IEnumerable many:
                    var (mine, other) = (((IEnumerable)ours).Cast<object?>().ToList(), many.Cast<object?>().ToList());
                    Assert.That(mine, Has.Count.EqualTo(other.Count), where);
                    for (var i = 0; i < other.Count; i++)
                    {
                        Same(mine[i], other[i], $"{where}[{i}]");
                    }
                    break;
                case System.Numerics.Vector3 v:
                    var w = (System.Numerics.Vector3)ours;
                    Assert.That((w - v).Length(), Is.LessThan(1e-6f), where);
                    break;
                default:
                    if (ReferenceEquals(ours, theirs))
                    {
                        break;
                    }
                    foreach (var property in theirs.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0 && $"{theirs.GetType().Name}.{p.Name}" != NotShown))
                    {
                        Same(Member(ours, property.Name), property.GetValue(theirs), $"{where}.{property.Name}");
                    }
                    break;
            }
        }
    }
}

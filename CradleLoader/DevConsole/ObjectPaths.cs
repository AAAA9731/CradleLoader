using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace CradleLoader.DevConsole
{
    /// <summary>Return value when call invokes a void method, shown as (done).</summary>
    internal sealed class VoidResult
    {
        internal static readonly VoidResult Instance = new VoidResult();

        public override string ToString() => "(done)";
    }

    /// <summary>
    /// Paths used by get/set/call/members: a type name (full or short, e.g. <c>nel.MTR</c>, <c>MTR</c>) followed by <c>.member</c> and <c>[index]</c>,
    /// e.g. <c>MTR.AItemIcon.Length</c>, <c>NelItem.OData["mtr_noel_tooth"].price</c>. <c>_</c> is the result of the last get/call.
    /// Both public and non-public members are accessible. When changing a member of a struct (Vector3 etc.), the changed value is written back along the path.
    /// </summary>
    internal static class ObjectPaths
    {
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private static Dictionary<string, List<Type>> byName;
        private static Dictionary<string, Type> byFullName;

        /// <summary>Result of the last get/call, used by writing <c>_</c> in a path.</summary>
        internal static object Last { get; set; }

        /// <summary>Where the path has reached: a value (instance) or a type (no member taken yet, only static members can follow).</summary>
        private readonly struct Place
        {
            internal Place(object value, Type type, bool isType)
            {
                Value = value;
                Type = type;
                IsType = isType;
            }

            internal object Value { get; }

            internal Type Type { get; }

            internal bool IsType { get; }

            /// <summary>A boxed struct: changing its members changes this box, which must be written back to where it came from.</summary>
            internal bool IsBoxedStruct => !IsType && Value != null && Type.IsValueType;
        }

        /// <summary>One step on the path: from Owner via Segment to Result.</summary>
        private readonly struct Step
        {
            internal Step(Place owner, string segment, Place result)
            {
                Owner = owner;
                Segment = segment;
                Result = result;
            }

            internal Place Owner { get; }

            internal string Segment { get; }

            internal Place Result { get; }
        }

        private sealed class Chain
        {
            internal Place Root;

            internal readonly List<Step> Steps = new List<Step>();

            internal Place Final => Steps.Count == 0 ? Root : Steps[Steps.Count - 1].Result;
        }

        internal static object Get(string path)
        {
            Place place = Resolve(Parse(path), path).Final;
            if (place.IsType)
            {
                throw new ConsoleUsageException("'" + path + "' is a type; add a member, or use members " + path + ".");
            }

            Last = place.Value;
            return place.Value;
        }

        internal static object Set(string path, string valueText)
        {
            List<string> segments = Parse(path);
            if (segments.Count < 2)
            {
                throw new ConsoleUsageException("Set needs a member, like Type.field.");
            }

            string last = segments[segments.Count - 1];
            Chain chain = Resolve(segments.GetRange(0, segments.Count - 1), path);
            Place owner = chain.Final;
            if (!owner.IsType && owner.Value == null)
            {
                throw new ConsoleUsageException(string.Join(".", segments.Take(segments.Count - 1)) + " is null.");
            }

            Assign(owner, last, type => ConsoleValues.Convert(valueText, type, last));
            WriteBack(chain);
            return Read(owner, last);
        }

        internal static object Call(string path, string[] args)
        {
            List<string> segments = Parse(path);
            if (segments.Count < 2)
            {
                throw new ConsoleUsageException("Call needs a method, like Type.Method.");
            }

            string name = segments[segments.Count - 1];
            Chain chain = Resolve(segments.GetRange(0, segments.Count - 1), path);
            Place owner = chain.Final;
            if (!owner.IsType && owner.Value == null)
            {
                throw new ConsoleUsageException(string.Join(".", segments.Take(segments.Count - 1)) + " is null.");
            }

            List<MethodInfo> candidates = Methods(owner, name).Where(m => !m.ContainsGenericParameters).ToList();
            if (candidates.Count == 0)
            {
                throw new ConsoleUsageException("No method '" + name + "' on " + owner.Type.Name + ".");
            }

            // Only overloads with a matching argument count and all conversions succeeding are considered; the highest score wins (see TryBind): string/object score 1, other types 2.
            Exception lastError = null;
            bool skippedByRef = false;
            MethodInfo best = null;
            object[] bestValues = null;
            int bestScore = int.MinValue;
            foreach (MethodInfo method in candidates)
            {
                if (method.GetParameters().Any(p => p.ParameterType.IsByRef))
                {
                    skippedByRef = true;
                    continue;
                }

                if (!TryBind(method, args, out object[] values, out int score, out Exception error))
                {
                    lastError = error ?? lastError;
                    continue;
                }

                if (score > bestScore)
                {
                    best = method;
                    bestValues = values;
                    bestScore = score;
                }
            }

            if (best == null)
            {
                if (lastError != null)
                {
                    throw lastError;
                }

                string note = skippedByRef ? " (overloads with ref/out parameters can't be called from the console)" : string.Empty;
                throw new ConsoleUsageException(name + " doesn't take " + args.Length + " argument(s): " + string.Join(" | ", candidates.Select(Signature)) + note);
            }

            object result = best.Invoke(best.IsStatic ? null : owner.Value, bestValues);
            if (!best.IsStatic && owner.IsBoxedStruct)
            {
                WriteBack(chain);
            }

            if (best.ReturnType == typeof(void))
            {
                return VoidResult.Instance;
            }

            Last = result;
            return result;
        }

        /// <summary>Converts command-line arguments by method parameter; a final params array takes all the rest. Higher score means more specific.</summary>
        private static bool TryBind(MethodInfo method, string[] args, out object[] values, out int score, out Exception error)
        {
            ParameterInfo[] parameters = method.GetParameters();
            values = new object[parameters.Length];
            score = 0;
            error = null;
            bool hasParams = parameters.Length > 0 && parameters[parameters.Length - 1].IsDefined(typeof(ParamArrayAttribute), false);
            int fixedCount = hasParams ? parameters.Length - 1 : parameters.Length;
            int required = parameters.Take(fixedCount).Count(p => !p.IsOptional);
            if (args.Length < required || (!hasParams && args.Length > parameters.Length))
            {
                return false;
            }

            try
            {
                for (int i = 0; i < fixedCount; i++)
                {
                    if (i < args.Length)
                    {
                        values[i] = ConsoleValues.Convert(args[i], parameters[i].ParameterType, parameters[i].Name);
                        score += Specificity(parameters[i].ParameterType);
                    }
                    else
                    {
                        values[i] = DefaultValueOf(parameters[i]);
                    }
                }

                if (hasParams)
                {
                    Type element = parameters[parameters.Length - 1].ParameterType.GetElementType();
                    int count = Math.Max(0, args.Length - fixedCount);
                    var rest = Array.CreateInstance(element, count);
                    for (int i = 0; i < count; i++)
                    {
                        rest.SetValue(ConsoleValues.Convert(args[fixedCount + i], element, parameters[parameters.Length - 1].Name), i);
                        score += Specificity(element);
                    }

                    values[parameters.Length - 1] = rest;
                    score -= 1;
                }

                return true;
            }
            catch (ConsoleUsageException ex)
            {
                error = ex;
                return false;
            }
        }

        private static int Specificity(Type type) => type == typeof(string) || type == typeof(object) ? 1 : 2;

        /// <summary>Default value of a parameter; Mono sometimes reports enum defaults as the underlying integer, so convert back to the enum.</summary>
        private static object DefaultValueOf(ParameterInfo parameter)
        {
            object value = parameter.DefaultValue;
            if (value is DBNull || value == Missing.Value)
            {
                return ConsoleValues.DefaultOf(parameter.ParameterType);
            }

            Type type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
            return value != null && type.IsEnum && !type.IsInstanceOfType(value) ? Enum.ToObject(type, value) : value;
        }

        /// <summary>Lists fields, properties and methods on a type or value (names containing filter), including inherited ones.</summary>
        internal static string Members(string path, string filter)
        {
            Place place = Resolve(Parse(path), path).Final;
            bool statics = place.IsType;
            var lines = new List<string>();
            for (Type type = place.Type; type != null && type != typeof(object); type = type.BaseType)
            {
                BindingFlags flags = statics ? AnyStatic : AnyInstance | AnyStatic;
                foreach (MemberInfo member in type.GetMembers(flags))
                {
                    if (filter.Length > 0 && member.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    switch (member)
                    {
                        case FieldInfo field when !field.Name.Contains("<"):
                            lines.Add((field.IsStatic ? "static " : "") + (field.IsLiteral ? "const " : "field ") + ConsoleValues.TypeName(field.FieldType) + " " + field.Name);
                            break;
                        case PropertyInfo property when property.GetIndexParameters().Length == 0:
                            bool isStatic = (property.GetGetMethod(true) ?? property.GetSetMethod(true))?.IsStatic == true;
                            lines.Add((isStatic ? "static " : "") + "prop  " + ConsoleValues.TypeName(property.PropertyType) + " " + property.Name);
                            break;
                        case MethodInfo method when !method.IsSpecialName:
                            lines.Add((method.IsStatic ? "static " : "") + "call  " + Signature(method));
                            break;
                    }
                }
            }

            lines = lines.Distinct().ToList();
            return place.Type.FullName + (statics ? " (static members)" : "") + ": " + lines.Count + "\n  " + string.Join("\n  ", lines.Take(200))
                + (lines.Count > 200 ? "\n  … " + (lines.Count - 200) + " more; add a filter" : "");
        }

        /// <summary>Types whose full name contains text (case-insensitive); those whose short name equals text come first.</summary>
        internal static IEnumerable<Type> FindTypes(string text)
        {
            EnsureTypes();
            return byFullName.Values.Distinct()
                .Where(t => t.FullName != null && t.FullName.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(t => t.Name.Equals(text, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(t => t.FullName.Length);
        }

        /// <summary>
        /// Completion: without a dot gives type short names; with a dot resolves the part before it and gives its members (including inherited ones).
        /// Resolving the part before reads those fields and properties (property getters run).
        /// </summary>
        internal static IEnumerable<string> Complete(string prefix)
        {
            int dot = prefix.LastIndexOf('.');
            if (dot < 0)
            {
                EnsureTypes();
                return byName.Keys.Where(n => n.IndexOf('.') < 0 && n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    .Concat(prefix.Length == 0 ? new[] { "_" } : Array.Empty<string>())
                    .Take(400)
                    .Select(n => n + ".")
                    .ToList();
            }

            string parentPath = prefix.Substring(0, dot);
            Place parent;
            try
            {
                parent = Resolve(Parse(parentPath), parentPath).Final;
            }
            catch (Exception)
            {
                // The part before may still be just a namespace: give the types in that namespace.
                EnsureTypes();
                return byFullName.Keys.Where(n => n.StartsWith(parentPath + ".", StringComparison.Ordinal) && n.IndexOf('.', parentPath.Length + 1) < 0)
                    .Select(n => n + ".")
                    .ToList();
            }

            var names = new List<string>();
            for (Type type = parent.Type; type != null && type != typeof(object); type = type.BaseType)
            {
                BindingFlags flags = parent.IsType ? AnyStatic : AnyInstance | AnyStatic;
                foreach (MemberInfo member in type.GetMembers(flags))
                {
                    if (member is FieldInfo field && !field.Name.Contains("<") || member is PropertyInfo || member is MethodInfo { IsSpecialName: false })
                    {
                        names.Add(member.Name);
                    }
                    else if (member is Type nested && parent.IsType && type == parent.Type)
                    {
                        names.Add(nested.Name);
                    }
                }
            }

            return names.Distinct().Select(n => parentPath + "." + n).ToList();
        }

        private static string Signature(MethodInfo method) =>
            ConsoleValues.TypeName(method.ReturnType) + " " + method.Name + "(" + string.Join(", ", method.GetParameters().Select(p =>
                (p.IsDefined(typeof(ParamArrayAttribute), false) ? "params " : "") + ConsoleValues.TypeName(p.ParameterType) + " " + p.Name + (p.IsOptional ? "?" : ""))) + ")";

        // Path resolution

        /// <summary>Splits on <c>.</c> and <c>[...]</c>; index segments keep their brackets.</summary>
        private static List<string> Parse(string path)
        {
            var segments = new List<string>();
            var current = new StringBuilder();
            string text = (path ?? string.Empty).Trim();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '.')
                {
                    Flush();
                }
                else if (c == '[')
                {
                    Flush();
                    int end = IndexClose(text, i);
                    segments.Add(text.Substring(i, end - i + 1));
                    i = end;
                }
                else
                {
                    current.Append(c);
                }
            }

            Flush();
            if (segments.Count == 0)
            {
                throw new ConsoleUsageException("Empty path.");
            }

            return segments;

            void Flush()
            {
                if (current.Length > 0)
                {
                    segments.Add(current.ToString().Trim());
                    current.Clear();
                }
            }
        }

        private static int IndexClose(string text, int open)
        {
            bool quoted = false;
            for (int i = open + 1; i < text.Length; i++)
            {
                if (text[i] == '"')
                {
                    quoted = !quoted;
                }
                else if (text[i] == ']' && !quoted)
                {
                    return i;
                }
            }

            throw new ConsoleUsageException("Missing ] in path.");
        }

        private static bool IsIndex(string segment) => segment.StartsWith("[", StringComparison.Ordinal);

        private static Chain Resolve(List<string> segments, string path)
        {
            var chain = new Chain();
            int start;
            if (segments[0] == "_")
            {
                chain.Root = new Place(Last, Last?.GetType() ?? typeof(object), false);
                start = 1;
            }
            else
            {
                // Type names may include namespaces and nesting, so take the longest prefix that matches a type. An ambiguous short name records an error first, which is dropped if a longer prefix matches.
                Type type = null;
                ConsoleUsageException ambiguity = null;
                start = 0;
                for (int k = 1; k <= segments.Count && !IsIndex(segments[k - 1]); k++)
                {
                    Type found;
                    try
                    {
                        found = FindType(string.Join(".", segments.Take(k)), allowShortName: true);
                    }
                    catch (ConsoleUsageException ex)
                    {
                        ambiguity ??= ex;
                        continue;
                    }

                    if (found != null)
                    {
                        type = found;
                        start = k;
                    }
                }

                if (type == null)
                {
                    throw ambiguity ?? new ConsoleUsageException("No type matches the start of '" + path + "'. Try find " + segments[0] + ".");
                }

                chain.Root = new Place(null, type, true);
            }

            Place place = chain.Root;
            for (int i = start; i < segments.Count; i++)
            {
                if (!place.IsType && place.Value == null)
                {
                    throw new ConsoleUsageException(string.Join(".", segments.Take(i)) + " is null.");
                }

                object value = Read(place, segments[i]);
                var next = new Place(value, value?.GetType() ?? typeof(object), false);
                chain.Steps.Add(new Step(place, segments[i], next));
                place = next;
            }

            return chain;
        }

        /// <summary>When the end of the chain is a boxed struct, writes the changed boxes back level by level until reaching a reference type or the type itself.</summary>
        private static void WriteBack(Chain chain)
        {
            Place current = chain.Final;
            for (int i = chain.Steps.Count - 1; i >= 0 && current.IsBoxedStruct; i--)
            {
                Step step = chain.Steps[i];
                object boxed = current.Value;
                Assign(step.Owner, step.Segment, _ => boxed);
                current = step.Owner;
            }
        }

        private static object Read(Place owner, string segment)
        {
            if (IsIndex(segment))
            {
                return ReadIndex(owner, segment);
            }

            MemberInfo member = FindMember(owner, segment);
            switch (member)
            {
                case FieldInfo field:
                    return field.GetValue(field.IsStatic ? null : owner.Value);
                case PropertyInfo property:
                    MethodInfo getter = property.GetGetMethod(true) ?? throw new ConsoleUsageException(property.Name + " has no getter.");
                    return getter.Invoke(getter.IsStatic ? null : owner.Value, null);
            }

            // Parameterless methods with a return value can also be read without parentheses (e.g. x.ToString); use call for ones with arguments.
            MethodInfo method = Methods(owner, segment).FirstOrDefault(m => m.GetParameters().Length == 0 && m.ReturnType != typeof(void) && !m.ContainsGenericParameters);
            if (method != null)
            {
                return method.Invoke(method.IsStatic ? null : owner.Value, null);
            }

            throw new ConsoleUsageException("No member '" + segment + "' on " + owner.Type.FullName + (owner.IsType ? " (static)" : "") + ". Try members.");
        }

        /// <summary>Assigns a field, property or indexer; <paramref name="valueFor"/> gives the value for the target type.</summary>
        private static void Assign(Place owner, string segment, Func<Type, object> valueFor)
        {
            if (IsIndex(segment))
            {
                AssignIndex(owner, segment, valueFor);
                return;
            }

            MemberInfo member = FindMember(owner, segment) ?? throw new ConsoleUsageException("No field or property '" + segment + "' on " + owner.Type.Name + ".");
            switch (member)
            {
                case FieldInfo field:
                    if (field.IsLiteral)
                    {
                        throw new ConsoleUsageException(field.Name + " is a constant; it's compiled into the code that uses it and can't be changed.");
                    }

                    if (field.IsInitOnly)
                    {
                        Plugin.Logger.LogWarning("[CradleLoader.DevConsole] Writing read-only field " + field.DeclaringType?.FullName + "." + field.Name + ".");
                    }

                    field.SetValue(field.IsStatic ? null : owner.Value, valueFor(field.FieldType));
                    break;
                case PropertyInfo property:
                    MethodInfo setter = property.GetSetMethod(true)
                        ?? throw new ConsoleUsageException(property.Name + " has no setter" + (property.PropertyType.IsValueType ? " (it's a struct, so a change to its members can't be stored back)." : "."));
                    setter.Invoke(setter.IsStatic ? null : owner.Value, new[] { valueFor(property.PropertyType) });
                    break;
                default:
                    throw new ConsoleUsageException("Can't set " + segment + ".");
            }
        }

        private static MemberInfo FindMember(Place owner, string name)
        {
            foreach (StringComparison comparison in new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase })
            {
                for (Type type = owner.Type; type != null; type = type.BaseType)
                {
                    BindingFlags flags = owner.IsType ? AnyStatic : AnyInstance | AnyStatic;
                    MemberInfo member = type.GetFields(flags).Cast<MemberInfo>()
                        .Concat(type.GetProperties(flags).Where(p => p.GetIndexParameters().Length == 0))
                        .FirstOrDefault(m => string.Equals(m.Name, name, comparison));
                    if (member != null)
                    {
                        return member;
                    }
                }
            }

            return null;
        }

        private static IEnumerable<MethodInfo> Methods(Place owner, string name)
        {
            var seen = new HashSet<string>();
            for (Type type = owner.Type; type != null; type = type.BaseType)
            {
                BindingFlags flags = owner.IsType ? AnyStatic : AnyInstance | AnyStatic;
                foreach (MethodInfo method in type.GetMethods(flags))
                {
                    if (string.Equals(method.Name, name, StringComparison.OrdinalIgnoreCase) && seen.Add(Signature(method)))
                    {
                        yield return method;
                    }
                }
            }
        }

        private static object ReadIndex(Place owner, string segment)
        {
            string key = segment.Substring(1, segment.Length - 2).Trim();
            object target = owner.Value ?? throw new ConsoleUsageException("Can't index a type.");
            switch (target)
            {
                case Array array:
                    return array.GetValue(Index(key, array.Length));
                case IList list:
                    return list[Index(key, list.Count)];
            }

            (PropertyInfo indexer, object index) = Indexer(owner.Type, key);
            return indexer.GetValue(target, new[] { index });
        }

        private static void AssignIndex(Place owner, string segment, Func<Type, object> valueFor)
        {
            string key = segment.Substring(1, segment.Length - 2).Trim();
            object target = owner.Value ?? throw new ConsoleUsageException("Can't index a type.");
            switch (target)
            {
                case Array array:
                    array.SetValue(valueFor(array.GetType().GetElementType()), Index(key, array.Length));
                    return;
                case IList list:
                    list[Index(key, list.Count)] = valueFor(ElementTypeOf(target.GetType()));
                    return;
            }

            (PropertyInfo indexer, object index) = Indexer(owner.Type, key);
            if (indexer.GetSetMethod(true) == null)
            {
                throw new ConsoleUsageException(owner.Type.Name + "[...] can't be set.");
            }

            indexer.SetValue(target, valueFor(indexer.PropertyType), new[] { index });
        }

        /// <summary>The T of IList&lt;T&gt;; object when not a generic list.</summary>
        private static Type ElementTypeOf(Type listType)
        {
            Type generic = listType.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IList<>));
            return generic?.GetGenericArguments()[0] ?? typeof(object);
        }

        /// <summary>Single-argument indexer: in reflection order, the first one that accepts this key.</summary>
        private static (PropertyInfo Indexer, object Key) Indexer(Type type, string key)
        {
            string text = Unquote(key);
            var tried = new List<string>();
            for (; type != null; type = type.BaseType)
            {
                foreach (PropertyInfo indexer in type.GetProperties(AnyInstance).Where(p => p.GetIndexParameters().Length == 1))
                {
                    Type keyType = indexer.GetIndexParameters()[0].ParameterType;
                    try
                    {
                        return (indexer, ConsoleValues.Convert(text, keyType, "index"));
                    }
                    catch (ConsoleUsageException)
                    {
                        tried.Add(keyType.Name);
                    }
                }
            }

            throw new ConsoleUsageException(tried.Count == 0
                ? "This value can't be indexed."
                : "[" + key + "] doesn't fit the index type (" + string.Join(", ", tried.Distinct()) + ").");
        }

        private static int Index(string key, int length)
        {
            if (!int.TryParse(key, out int index))
            {
                throw new ConsoleUsageException("Index must be a number: [" + key + "].");
            }

            if (index < 0)
            {
                index += length;
            }

            if (index < 0 || index >= length)
            {
                throw new ConsoleUsageException("Index " + key + " is out of range (0.." + (length - 1) + ").");
            }

            return index;
        }

        private static string Unquote(string text) =>
            text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"' ? text.Substring(1, text.Length - 2) : text;

        // Type lookup

        private static Type FindType(string name, bool allowShortName)
        {
            EnsureTypes();
            if (byFullName.TryGetValue(name, out Type exact))
            {
                return exact;
            }

            if (!allowShortName || !byName.TryGetValue(name, out List<Type> candidates))
            {
                return null;
            }

            if (candidates.Count == 1)
            {
                return candidates[0];
            }

            // Short name clash: take the highest Rank (game assemblies first, then CradleLoader); a clash at the same rank is an error, so the player writes the full name.
            Type preferred = candidates.OrderBy(Rank).First();
            if (candidates.Count(t => Rank(t) == Rank(preferred)) > 1)
            {
                throw new ConsoleUsageException("'" + name + "' could be " + string.Join(", ", candidates.Select(t => t.FullName).Take(8)) + ". Write the full name.");
            }

            return preferred;
        }

        private static int Rank(Type type)
        {
            switch (type.Assembly.GetName().Name)
            {
                case "Assembly-CSharp": return 0;
                case "unsafeAssem": return 1;
                case "CradleLoader": return 2;
                case "better": case "pixelliner": return 3;
                default: return type.Assembly.GetName().Name.StartsWith("Unity", StringComparison.Ordinal) ? 5 : 4;
            }
        }

        private static void EnsureTypes()
        {
            if (byFullName != null)
            {
                return;
            }

            var full = new Dictionary<string, Type>(StringComparer.Ordinal);
            var shortNames = new Dictionary<string, List<Type>>(StringComparer.Ordinal);
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string assemblyName = assembly.GetName().Name;
                if (assemblyName.StartsWith("System", StringComparison.Ordinal) && assemblyName != "System" || assemblyName.StartsWith("Microsoft", StringComparison.Ordinal))
                {
                    continue;
                }

                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types.Where(t => t != null).ToArray();
                }
                catch
                {
                    continue;
                }

                foreach (Type type in types)
                {
                    if (type.FullName == null || type.FullName.Contains("<") || type.IsGenericTypeDefinition)
                    {
                        continue;
                    }

                    string fullName = type.FullName.Replace('+', '.');
                    if (!full.ContainsKey(fullName))
                    {
                        full[fullName] = type;
                    }

                    // Short names of nested types use "Outer.Inner", e.g. ENHA.Enhancer.
                    string shortName = type.DeclaringType != null && type.Namespace != null && fullName.StartsWith(type.Namespace + ".", StringComparison.Ordinal)
                        ? fullName.Substring(type.Namespace.Length + 1)
                        : type.DeclaringType != null ? fullName : type.Name;
                    if (!shortNames.TryGetValue(shortName, out List<Type> list))
                    {
                        shortNames[shortName] = list = new List<Type>();
                    }

                    list.Add(type);
                }
            }

            // Public types in the System namespace of mscorlib (the assembly of typeof(object)) are also found by short name; existing short names are not overridden.
            foreach (Type type in typeof(object).Assembly.GetTypes().Where(t => t.IsPublic && t.Namespace == "System"))
            {
                full[type.FullName] = type;
                if (!shortNames.ContainsKey(type.Name))
                {
                    shortNames[type.Name] = new List<Type> { type };
                }
            }

            byName = shortNames;
            byFullName = full;
        }
    }
}

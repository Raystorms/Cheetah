// The game's ScriptableObjects: one Purr `data` type per standalone class or closed family and one row per asset.
// A field typed by one is simulation state that says which asset (`default` is none,
// `==` says whether two are the same), and a read of the asset's field is the build's constant. A method or a
// property with code is a function of the row, `ItemData_Worth(ItemData self)`. What the build can't hold of an
// asset (Unity's own objects, a class that is no data: Lowerer.Data.cs) is left out of the row and refused where the simulation's code reads it; a
// write is refused, as are making, copying and loading an asset at run time.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PurrNet.Cheetah.CSharp
{
    public sealed partial class Lowerer
    {
        // A ScriptableObject class of the game's: its assets are the rows of a data type.
        static bool IsAssetClass(ITypeSymbol type) =>
            type is INamedTypeSymbol named && named.TypeKind == TypeKind.Class && named.DeclaringSyntaxReferences.Length > 0 && !IsGenerated(named) && IsScriptable(named);

        // One field of a data type, as the build holds it: its Purr type, or why it isn't held (`Unity` where it is
        // Unity's own object, which a shown line reads).
        sealed class AssetField
        {
            public IFieldSymbol Member;
            public string Type;
            public string Why;
            public bool Unity;
        }

        readonly Dictionary<INamedTypeSymbol, List<AssetField>> assetLayouts = new Dictionary<INamedTypeSymbol, List<AssetField>>(SymbolEqualityComparer.Default);

        // What Unity saves of an asset: its class's fields and its base classes' (public, or [SerializeField]), in
        // the order they are declared, the base's first.
        List<AssetField> AssetLayout(INamedTypeSymbol type)
        {
            if (assetLayouts.TryGetValue(type, out var known))
                return known;
            var layout = new List<AssetField>();
            assetLayouts[type] = layout;
            var chain = new List<INamedTypeSymbol>();
            for (var t = type; t != null && IsAssetClass(t); t = t.BaseType)
                chain.Insert(0, t);
            foreach (var owner in chain)
                foreach (var field in owner.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsStatic && !f.IsConst && !f.IsImplicitlyDeclared))
                {
                    var entry = new AssetField { Member = field };
                    layout.Add(entry);
                    // (a class by its name, which the bake doesn't write yet: Lowerer.Values.Hierarchy.cs)
                    if (FilledByAsset(field) is string filled)
                    {
                        entry.Why = filled;
                        continue;
                    }
                    if (!Serialized(field, null))
                    {
                        entry.Why = $"`{field.Name}` isn't saved with the asset. Make it public or mark it [SerializeField]";
                        continue;
                    }
                    if (field.Type is INamedTypeSymbol unsaved && !IsCollection(unsaved, "List") && unsaved.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic")
                    {
                        entry.Why = $"`{field.Name}` is a {Describe(field.Type)}, which Unity can't save with the asset. Use a List or an array";
                        continue;
                    }
                    if ((IsUnityOwn(field.Type) || HoldsTiles(field.Type) && !tileFields.Contains(field.OriginalDefinition)) && !prefabs.Contains(field))
                    {
                        entry.Unity = true;
                        entry.Why = $"`{field.Name}` is a {Describe(field.Type)}, a Unity object that simulated code can't use";
                        continue;
                    }
                    // (a row is of one size but for its lists, so a list in it can't be of things that have lists)
                    if ((field.Type is IArrayTypeSymbol many ? many.ElementType : IsCollection(field.Type, "List") ? ((INamedTypeSymbol)field.Type).TypeArguments[0] : null) is INamedTypeSymbol each && !prefabs.Contains(field) && ListIn(each) is string within)
                    {
                        entry.Why = within.Length > 0
                            ? $"`{field.Name}` can't be read in simulated code, because each `{each.Name}` in it has {within}. Make `{each.Name}` a ScriptableObject of its own, and list those"
                            : $"`{field.Name}` can't be read in simulated code, because it is a list of {Describe(each)}. Put each in a ScriptableObject of its own, and list those";
                        continue;
                    }
                    // Its type, said where it is read rather than where it is declared: a field the simulation never
                    // reads can be anything Unity saves
                    int said = diagnostics.Count;
                    var at = field.DeclaringSyntaxReferences[0].GetSyntax();
                    string text = AssetFieldType(field, at);
                    if (diagnostics.Count > said)
                    {
                        entry.Why = $"`{field.Name}` can't be read in simulated code. " + diagnostics[said].Message.TrimEnd('.');
                        diagnostics.RemoveRange(said, diagnostics.Count - said);
                        continue;
                    }
                    entry.Type = text;
                }
            return layout;
        }

        // Names a field's type for the namespace being written: a layout is kept from wherever it was first asked for
        string AssetFieldType(IFieldSymbol field, SyntaxNode at)
        {
            var element = field.Type is IArrayTypeSymbol array ? array.ElementType : null;
            return element != null
                ? "List<" + (prefabs.Contains(field) ? PrefabType(element, field, at) : TypeName(element, at)) + ">"
                : prefabs.Contains(field) ? PrefabType(field.Type, field, at) : TypeName(field.Type, at);
        }

        // The list a struct has, or a curve, which is a list of keys: "a list, `drops`". Empty where the type is one
        // itself, null where it has none.
        string ListIn(ITypeSymbol type)
        {
            if (type is IArrayTypeSymbol || type is INamedTypeSymbol own && (IsShared(own) || IsCurveValue(own)))
                return "";
            if (!(type is INamedTypeSymbol { TypeKind: TypeKind.Struct } holder) || holder.DeclaringSyntaxReferences.Length == 0)
                return null;
            foreach (var field in holder.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsStatic))
                if (ListIn(field.Type) is string found)
                    return found.Length > 0 ? found : (field.Type is INamedTypeSymbol curve && IsCurveValue(curve) ? "an " + curve.Name : "a list").Replace("an Gradient", "a Gradient") + $", `{(field.AssociatedSymbol ?? field).Name}`";
            return null;
        }

        AssetField AssetFieldOf(IFieldSymbol field) =>
            field != null && IsAssetClass(field.ContainingType) ? AssetLayout(field.ContainingType).FirstOrDefault(f => Same(f.Member, field)) : null;

        // A closed family has one data type, named for the abstract root. The concrete scripts
        // share its row numbers. Tag zero belongs to default, the others are in ordinal class order.
        Dictionary<ISymbol, INamedTypeSymbol[]> assetKinds;

        INamedTypeSymbol[] AssetKinds(INamedTypeSymbol root)
        {
            assetKinds ??= compilation.GetSymbolsWithName(_ => true, SymbolFilter.Type).OfType<INamedTypeSymbol>()
                .Where(t => IsAssetClass(t.BaseType) && IsAssetClass(t))
                .GroupBy(t => (ISymbol)t.BaseType.OriginalDefinition, SymbolEqualityComparer.Default)
                .ToDictionary(group => group.Key, group => group.OrderBy(MetadataName, StringComparer.Ordinal).ToArray(), SymbolEqualityComparer.Default);
            return assetKinds.TryGetValue(root.OriginalDefinition, out INamedTypeSymbol[] kinds) ? kinds : Array.Empty<INamedTypeSymbol>();
        }

        static string AssetClassRefusal(INamedTypeSymbol type, INamedTypeSymbol[] kinds)
        {
            string fix = IsTileAsset(type) ? "Give each kind of tile its own class that derives directly from Tile." : "Give each kind of asset its own class that derives directly from ScriptableObject.";
            if (type.IsGenericType)
                return $"`{type.Name}` is generic, so simulated code can't use its assets. {fix}";
            if (type.BaseType is INamedTypeSymbol parent && IsAssetClass(parent))
                return IsTileAsset(type) ? $"`{type.Name}` derives from `{parent.Name}`, and simulated code doesn't support asset classes that inherit from each other. {fix}"
                    : $"`{type.Name}` is a derived asset. Store `{parent.Name}` references and test them with `is {type.Name}`.";
            if (!IsTileAsset(type) && IsScriptable(type.BaseType) && !IsUnity(type.BaseType))
                return $"`{type.Name}` inherits from an asset outside this compilation. Keep the whole asset family in one assembly.";
            if (kinds.Length == 0)
                return type.IsAbstract ? $"`{type.Name}` is abstract and has no concrete asset classes in this compilation. {fix}" : null;
            if (IsTileAsset(type))
                return $"`{kinds[0].Name}` derives from `{type.Name}`, and simulated code doesn't support asset classes that inherit from each other. {fix}";
            if (!type.IsAbstract || type.BaseType?.Name != "ScriptableObject" || !IsUnity(type.BaseType))
                return $"An asset family needs an abstract root derived directly from ScriptableObject. Make `{type.Name}` that root.";
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal) { "purrClass" };
            // Row fields share one namespace. Former names need only be unambiguous in a single script's YAML.
            HashSet<string> inherited = new HashSet<string>(StringComparer.Ordinal);
            foreach (INamedTypeSymbol member in new[] { type }.Concat(kinds))
            {
                if (IsDev(member))
                    return $"Remove [Dev] from `{member.Name}`. Asset families must be present in every build.";
                if (!Same(member, type) && (!member.IsSealed || member.IsGenericType))
                    return $"`{member.Name}` must be sealed and non-generic. Use one level of asset inheritance.";
                HashSet<string> keys = Same(member, type) ? inherited : new HashSet<string>(inherited, StringComparer.Ordinal);
                foreach (ISymbol item in member.GetMembers())
                {
                    if (item is IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator, Name: "op_Equality" or "op_Inequality" })
                        return $"Asset equality compares rows. Replace equality operators on `{member.Name}` with a named method.";
                    if (item.IsStatic || item.IsImplicitlyDeclared) continue;
                    if (item.IsVirtual || item.IsAbstract || item.IsOverride)
                        return $"`{member.Name}.{item.Name}` needs virtual dispatch. Use non-virtual asset members and branch with `is` instead.";
                    if (!(item is IFieldSymbol field)) continue;
                    bool saved = Serialized(field, null);
                    if (field.Name == "name" || saved && !names.Add(field.Name))
                        return $"Rename `{member.Name}.{field.Name}`. Serialized field names must be unique across the `{type.Name}` family, including reserved names `name` and `purrClass`.";
                    if (!saved) continue;
                    foreach (string key in FormerNames(field).Append(field.Name).Distinct(StringComparer.Ordinal))
                        if (!keys.Add(key))
                            return $"The serialized key `{key}` names multiple fields in `{member.Name}`. Check inherited fields and [FormerlySerializedAs].";
                }
            }
            return null;
        }

        // ---- The data type ----

        // `data ItemData { string name; int maxStack = 99; Prefab<Turret> prefab; }`: the asset's name, then each field
        // the build holds, with its C# initializer as the value a row that doesn't say one has.
        void AssetShape(ClassDeclarationSyntax syntax, INamedTypeSymbol symbol)
        {
            INamedTypeSymbol[] kinds = AssetKinds(symbol);
            if (AssetClassRefusal(symbol, kinds) is string refused)
            {
                Report(syntax.Identifier, "PCS0565", refused);
                return;
            }
            assetTypes.Add(symbol);
            Declare(symbol, syntax, syntax.Identifier);
            // Declare each field once. The bake reads just the concrete script's layout.
            List<AssetField> layout = new List<AssetField>(AssetLayout(symbol));
            foreach (INamedTypeSymbol kind in kinds)
                layout.AddRange(AssetLayout(kind).Where(f => Same(f.Member.ContainingType, kind)));
            Line(0, "data " + symbol.Name);
            Line(0, "{");
            // Object.name, which a game reads of an asset; the game's own `name` field is that
            if (!layout.Any(f => f.Member.Name == "name"))
                Line(1, "string name;");
            if (kinds.Length > 0)
                Line(1, "int purrClass;");
            if (IsTileAsset(symbol)) // (Unity.Tilemaps, TileRow)
                Line(1, "Tiles.Tile " + TileOfRow + ";");
            var saved = model;
            foreach (var field in layout.Where(f => f.Type != null))
            {
                var declared = field.Member.DeclaringSyntaxReferences[0].GetSyntax() as VariableDeclaratorSyntax;
                model = ModelOf(declared.SyntaxTree);
                From(declared);
                Named(declared.Identifier, field.Member.Name, "a field", declares: false);
                string value = null;
                if (declared.Initializer?.Value is ExpressionSyntax initial)
                    value = field.Member.Type is IArrayTypeSymbol && Strip(initial) is ArrayCreationExpressionSyntax made && made.Initializer != null
                        ? "[" + string.Join(", ", made.Initializer.Expressions.Select(Expression)) + "]"
                        : field.Member.Type is IArrayTypeSymbol && Strip(initial) is ImplicitArrayCreationExpressionSyntax implicitly
                        ? "[" + string.Join(", ", implicitly.Initializer.Expressions.Select(Expression)) + "]"
                        : field.Member.Type is IArrayTypeSymbol && Strip(initial) is InitializerExpressionSyntax list
                        ? "[" + string.Join(", ", list.Expressions.Select(Expression)) + "]"
                        : field.Member.Type is IArrayTypeSymbol ? null
                        : Expression(initial);
                Line(1, AssetFieldType(field.Member, declared) + " " + Word(field.Member.Name) + (value != null ? " = " + value : "") + ";");
            }
            model = saved;
            From(syntax);
            Line(0, "}");
            if (IsTileAsset(symbol)) // One that is no asset's, as a project may have none yet, and the rows are gone through
                Line(0, "data " + symbol.Name + " " + symbol.Name + "_None { }");
        }

        // The data types written, for the facts (AssetFacts)
        readonly List<INamedTypeSymbol> assetTypes = new List<INamedTypeSymbol>();

        // What the bake needs of each data type (`<assembly>.identities.json`'s "data"): its Purr name, its C# class,
        // the file Unity has it as a script of and the line, and each field a row holds, by its key in the asset's
        // YAML and its shape. In the order of their Purr names; null where the assembly writes none, so the facts of a
        // game with no ScriptableObject are as they were.
        string AssetFacts(Func<string, string> path, List<Shape> shapes, List<INamedTypeSymbol> enums)
        {
            if (assetTypes.Count == 0)
                return null;
            var json = new StringBuilder();
            bool first = true;
            foreach (var type in assetTypes.Distinct(SymbolEqualityComparer.Default).Cast<INamedTypeSymbol>().OrderBy(Qualified, StringComparer.Ordinal))
            {
                json.Append(first ? "\n" : ",\n");
                first = false;
                WriteAsset(type, AssetKinds(type));
            }
            return json.ToString();

            void WriteAsset(INamedTypeSymbol type, INamedTypeSymbol[] kinds)
            {
                // The file Unity has the class as a script of: the one named after it, as an identity's
                var parts = type.DeclaringSyntaxReferences.Select(r => r.GetSyntax()).OfType<ClassDeclarationSyntax>().ToList();
                var script = parts.FirstOrDefault(d => System.IO.Path.GetFileNameWithoutExtension(d.SyntaxTree.FilePath) == type.Name) ?? parts[0];
                var span = script.Identifier.GetLocation().GetLineSpan();
                string indent = kinds == null ? "    " : "";
                json.Append(indent).Append("    { \"name\": ").Append(Json(Qualified(type))).Append(", \"class\": ").Append(Json(MetadataName(type)))
                    .Append(IsTileAsset(type) ? ", \"tile\": true" : "").Append(DevKey(type)).Append(", \"file\": ").Append(Json(path(span.Path))).Append(", \"line\": ").Append(span.StartLinePosition.Line + 1);
                if (kinds is { Length: > 0 })
                {
                    json.Append(",\n      \"variants\": [\n");
                    for (int i = 0; i < kinds.Length; i++)
                    {
                        if (i > 0) json.Append(",\n");
                        WriteAsset(kinds[i], null);
                    }
                    json.Append("\n      ] }");
                    return;
                }
                json.Append(",\n").Append(indent).Append("      \"fields\": [");
                var held = AssetLayout(type).Where(f => f.Type != null).ToList();
                for (int i = 0; i < held.Count; i++)
                {
                    var field = held[i].Member;
                    json.Append(i == 0 ? "\n" : ",\n").Append(indent).Append("        { \"name\": ").Append(Json(field.Name)).Append(", \"key\": ").Append(Json(field.Name));
                    var formerly = FormerNames(field);
                    if (formerly.Count > 0)
                        json.Append(", \"formerly\": [").Append(string.Join(", ", formerly.Select(Json))).Append(']');
                    // The line that makes an entity from a prefab's field, as an identity's has it
                    if (prefabs.Contains(field) && prefabUses.TryGetValue(field, out var use))
                        json.Append(", \"spawned\": { \"file\": ").Append(Json(path(use.GetLocation().GetLineSpan().Path))).Append(", \"line\": ")
                            .Append(use.GetLocation().GetLineSpan().StartLinePosition.Line + 1).Append(" }");
                    json.Append(", \"shape\": ").Append(ShapeOf(field.Type, field, shapes, enums, prefabs.Contains(field) ? field : null)).Append(StartsFact(field, field.Type)).Append(" }");
                }
                json.Append(held.Count == 0 ? "] }" : "\n" + indent + "      ] }");
            }
        }

        static INamedTypeSymbol AssetRoot(INamedTypeSymbol type) =>
            IsAssetClass(type.BaseType) ? type.BaseType : type;

        // Only the root can be stored. A declaration pattern introduces a narrower C# local,
        // still the very same row, after checking the tag. Evaluate the source exactly once.
        string AssetTest(string row, ITypeSymbol source, ITypeSymbol target)
        {
            if (!(source is INamedTypeSymbol from) || !(target is INamedTypeSymbol to)
                || !IsAssetClass(from) || !IsAssetClass(to) || IsTileAsset(from))
                return null;
            INamedTypeSymbol root = AssetRoot(from);
            if (!root.IsAbstract || !Same(root, AssetRoot(to)))
                return null;
            Reach(root);
            if (Same(to, root))
                return OperandText(row) + " != default";
            int index = Array.FindIndex(AssetKinds(root), t => Same(t, to));
            return index < 0 ? null : Primary(row) + ".purrClass == " + (index + 1);
        }

        string AssetPattern(IsPatternExpressionSyntax pattern)
        {
            if (!(model.GetTypeInfo(pattern.Expression).Type is INamedTypeSymbol source) || !IsAssetClass(source) || IsTileAsset(source))
                return null;
            if (!AssetRoot(source).IsAbstract) return null;
            if (AsksForOne(pattern.Pattern) is bool there)
                return OperandText(Expression(pattern.Expression)) + (there ? " != default" : " == default");
            bool negated = pattern.Pattern is UnaryPatternSyntax not && not.IsKind(SyntaxKind.NotPattern);
            PatternSyntax inner = negated ? ((UnaryPatternSyntax)pattern.Pattern).Pattern : pattern.Pattern;
            INamedTypeSymbol tested = ClassOf(inner, model);
            if (!IsAssetClass(tested))
                return null;
            if (inner is DeclarationPatternSyntax { Designation: SingleVariableDesignationSyntax single }
                && model.GetDeclaredSymbol(single) is ILocalSymbol local)
            {
                string name = RowName(local);
                string test = AssetTest(name, source, tested);
                if (test == null) return null;
                string bind = Use("ValueNamed", ValueNamedCode) + "(" + Expression(pattern.Expression) + ", out "
                    + (OutMut(local) ? "mut " : "") + Reference(AssetRoot(source)) + " " + name + ")";
                return (negated ? "!(" : "(") + bind + " && " + test + ")";
            }
            string check = AssetTest(Expression(pattern.Expression), source, tested);
            return check != null && negated ? "!(" + check + ")" : check;
        }

        // ---- Its methods and properties: functions of the row ----

        // The parameter a data type's method or property is handed its row by: `ItemData self`.
        string RowParameter(ISymbol member) =>
            !member.IsStatic && IsAssetClass(member.ContainingType) ? Reference(AssetRoot(member.ContainingType)) + " self" : null;

        // `int ItemData_Total(ItemData self) { return ...; }`
        // (Its setter is plain C#'s: a write from the simulation's code is refused where it is written.)
        void AssetProperty(PropertyDeclarationSyntax syntax, IPropertySymbol property)
        {
            var body = (SyntaxNode)syntax.ExpressionBody ?? syntax.AccessorList?.Accessors.FirstOrDefault(a => a.Keyword.IsKind(SyntaxKind.GetKeyword));
            if (body == null)
                return;
            Begin(syntax, "function");
            Declare(property, syntax, syntax.Identifier);
            Analyze(body);
            Line(0, TypeName(property.Type, syntax) + " " + PurrName(property) + "(" + RowParameter(property) + ")");
            Line(0, "{");
            switch (body)
            {
                case ArrowExpressionClauseSyntax arrow:
                    Line(1, "return " + Expression(arrow.Expression) + ";");
                    break;
                case AccessorDeclarationSyntax get when get.ExpressionBody != null:
                    Line(1, "return " + Expression(get.ExpressionBody.Expression) + ";");
                    break;
                case AccessorDeclarationSyntax get when get.Body != null:
                    Statements(get.Body.Statements, 1);
                    break;
            }
            Line(0, "}");
        }

        // ---- Reads, calls and writes in the simulation's code ----

        // A name alone in a data type's method: the row's field, property or method, read through `self`.
        string AssetName(IdentifierNameSyntax id, ISymbol symbol)
        {
            if (symbol == null || symbol.IsStatic || !(symbol is IFieldSymbol || symbol is IPropertySymbol) || !IsAsset(symbol.ContainingType)
                || id.Parent is MemberAccessExpressionSyntax through && through.Name == id || id.Parent is MemberBindingExpressionSyntax)
                return null;
            return IsAssetClass(symbol.ContainingType) ? AssetRead(id, symbol, "self") : TileMember(id, symbol, symbol.ContainingType, null, "self");
        }

        // `item.maxStack`, `this.maxStack`, `item.name`, `item.Total`: a read of the row. Null for any other member.
        string AssetMember(MemberAccessExpressionSyntax m, ISymbol symbol)
        {
            if (symbol.IsStatic || !(symbol is IFieldSymbol || symbol is IPropertySymbol))
                return null;
            var receiver = model.GetTypeInfo(m.Expression).Type;
            if (IsTileAsset(receiver)) // (Unity.Tilemaps)
                return m.Expression is ThisExpressionSyntax ? TileMember(m, symbol, (INamedTypeSymbol)receiver, null, "self") : TileMember(m, symbol, (INamedTypeSymbol)receiver, Expression(m.Expression), null);
            if (!IsAssetClass(receiver))
                return null;
            string row = m.Expression is ThisExpressionSyntax ? "self" : Expression(m.Expression);
            // The asset's name, which the build keeps as the row's
            if (symbol.Name == "name" && symbol is IPropertySymbol && IsUnity(symbol.ContainingType))
                return WritesAsset(m) ? AssetWriteRefused(m, symbol, (INamedTypeSymbol)receiver) : row + ".name";
            if (!IsAssetClass(symbol.ContainingType))
                return null;
            return AssetRead(m, symbol, row);
        }

        string AssetRead(ExpressionSyntax at, ISymbol symbol, string row)
        {
            var owner = symbol.ContainingType;
            if (symbol is IPropertySymbol property)
            {
                if (IsAutoProperty(property))
                    return RefuseAt(at, "PCS0566", $"`{property.Name}` is an auto-property, which Unity doesn't save with the asset. Make it a field: `public {Describe(property.Type)} {property.Name};`");
                if (WritesAsset(at))
                    return AssetWriteRefused(at, symbol, owner);
                Reach(property);
                return Reference(property) + "(" + row + ")";
            }
            var field = AssetFieldOf((IFieldSymbol)symbol);
            if (WritesAsset(at))
                return AssetWriteRefused(at, symbol, owner);
            if (field?.Type == null)
                return RefuseAt(at, "PCS0566", (field?.Why ?? $"`{symbol.Name}` isn't saved with the asset") + (field != null && field.Unity ? ". " + PlainInstead : "."));
            return row + "." + symbol.Name;
        }

        // ...of an asset whose class is known, a tile or any other
        string AssetReadOf(ExpressionSyntax at, ISymbol symbol, INamedTypeSymbol type, string asset) =>
            IsTileAsset(type) ? TileMember(at, symbol, type, asset, null) : !IsAssetClass(symbol.ContainingType) ? symbol.Name == "name" ? Primary(asset) + ".name"
                : RefuseAt(at, "PCS0533", $"`{type.Name}.{symbol.Name}` has no simulated version. {PlainInstead}") : AssetRead(at, symbol, asset);

        // `item.Worth(2)`: the row's function, `ItemData_Worth(item, 2)`. And what makes, copies or loads an asset at
        // run time, refused. Null for any other call.
        string AssetCall(InvocationExpressionSyntax call, IMethodSymbol method)
        {
            if (AssetCallRefused(call, method) is string refused)
                return refused;
            if (method.IsStatic || !IsAssetClass(method.ContainingType) || method.MethodKind != MethodKind.Ordinary)
                return null;
            var on = ReceiverOf(call);
            string row = on == null || on is ThisExpressionSyntax ? "self" : IsTileAsset(method.ContainingType) ? TileRow(method.ContainingType) + "(" + Expression(on) + ")" : Expression(on);
            var passed = new List<string> { row };
            Gives(Known(method.OriginalDefinition), call);
            Reach(method);
            string arguments = Arguments(call);
            if (arguments.Length > 0)
                passed.Add(arguments);
            return Reference(method) + "(" + string.Join(", ", passed) + ")";
        }

        // A field or a property of an asset that is no object of Unity's: the row's, read or refused by the lowering
        static bool ReadsAsset(ISymbol symbol) =>
            symbol != null && !symbol.IsStatic && IsAsset(symbol.ContainingType)
            && (symbol is IFieldSymbol f && !IsUnityOwn(f.Type) || symbol is IPropertySymbol p && !IsUnityOwn(p.Type));

        // A call of Unity's that makes, copies or loads an asset of the game's, which the build bakes once
        static bool AsksForAsset(IMethodSymbol method)
        {
            method = method.ReducedFrom ?? method;
            if (!(method.ContainingType is INamedTypeSymbol owner) || !IsUnity(owner))
                return false;
            if (owner.Name == "ScriptableObject" && method.Name == "CreateInstance")
                return true;
            var made = method.ReturnType is IArrayTypeSymbol array ? array.ElementType : method.ReturnType;
            return (owner.Name == "Resources" && (method.Name == "Load" || method.Name == "LoadAll" || method.Name == "LoadAsync")
                    || owner.Name == "Object" && (method.Name == "Instantiate" || method.Name == "InstantiateAsync"))
                && (IsAsset(made) || method.Parameters.Any(p => IsAsset(p.Type)));
        }

        string AssetCallRefused(InvocationExpressionSyntax call, IMethodSymbol method)
        {
            if (!AsksForAsset(method))
                return null;
            var made = method.ReturnType is IArrayTypeSymbol array ? array.ElementType : method.ReturnType;
            string type = IsAsset(made) ? made.Name : method.TypeArguments.FirstOrDefault()?.Name ?? "ScriptableObject";
            switch (method.Name)
            {
                case "CreateInstance":
                    return RefuseAt(call, "PCS0560", $"`CreateInstance` isn't available in simulated code. Create the asset in the Project window and use it through a field: `public {type} {Lower(type)};`");
                case "Load":
                case "LoadAsync":
                    return RefuseAt(call, "PCS0561", $"`Resources.{method.Name}` isn't available in simulated code. Use a field set in the Inspector: `public {type} {Lower(type)};`");
                case "LoadAll":
                    return RefuseAt(call, "PCS0562", $"`Resources.LoadAll` isn't available in simulated code. Use a list set in the Inspector: `public List<{type}> {Lower(type)}s;`");
                default:
                    return RefuseAt(call, "PCS0563", $"`{method.Name}` can't copy an asset in simulated code. Copy the values you change into a struct: `public struct {type}State {{ ... }}`.");
            }
        }

        static string Lower(string name) => name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);

        // A name that is a data type's row inside its own method: `this`
        string AssetThis(ThisExpressionSyntax t) =>
            t.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault() is TypeDeclarationSyntax type && model.GetDeclaredSymbol(type) is INamedTypeSymbol owner && IsAssetClass(owner)
                ? IsTileAsset(owner) ? "self." + TileOfRow : "self" : null;

        // A row's value where a condition is wanted (`if (item)`, `!item`): whether there is one.
        string AssetValue(ExpressionSyntax e)
        {
            if (e is ParenthesizedExpressionSyntax || e is LiteralExpressionSyntax || e is DefaultExpressionSyntax || e is AssignmentExpressionSyntax || e is ConditionalExpressionSyntax)
                return null;
            var info = model.GetTypeInfo(e);
            if (!IsAsset(info.Type) || info.ConvertedType?.SpecialType != SpecialType.System_Boolean)
                return null;
            return "(" + Plain(e) + " != default)";
        }

        // `null` where a row goes, or compared with one: the row that is none
        bool AssetNull(LiteralExpressionSyntax literal) =>
            IsAsset(model.GetTypeInfo(literal).ConvertedType)
            || literal.Parent is BinaryExpressionSyntax compared && IsAsset(model.GetTypeInfo(compared.Left == literal ? compared.Right : compared.Left).Type);

        // Whether a place the code writes is reached through a row's field: `item.maxStack = 2`, `item.stats.hp++`,
        // `item.costs[0] = 1`, `item.tags.Add("x")`.
        static readonly HashSet<string> ListWriters = new HashSet<string>(StringComparer.Ordinal)
        {
            "Add", "AddRange", "Insert", "InsertRange", "Remove", "RemoveAt", "RemoveAll", "RemoveRange", "Clear", "Sort", "Reverse",
        };

        static bool WritesAsset(ExpressionSyntax e)
        {
            SyntaxNode at = e;
            while (true)
            {
                while (at.Parent is ParenthesizedExpressionSyntax)
                    at = at.Parent;
                if (IsWritten((ExpressionSyntax)at))
                    return true;
                switch (at.Parent)
                {
                    case MemberAccessExpressionSyntax m when m.Expression == at:
                        if (m.Parent is InvocationExpressionSyntax call && call.Expression == m && ListWriters.Contains(m.Name.Identifier.ValueText))
                            return true;
                        at = m;
                        continue;
                    case ElementAccessExpressionSyntax el when el.Expression == at:
                        at = el;
                        continue;
                }
                return false;
            }
        }

        // ...a write the lowering's own check of parameters leaves to these words
        bool ThroughAsset(ExpressionSyntax target)
        {
            for (var e = target; e != null; e = e is MemberAccessExpressionSyntax m ? m.Expression : e is ElementAccessExpressionSyntax el ? el.Expression : e is ParenthesizedExpressionSyntax p ? p.Expression : null)
                if (e is MemberAccessExpressionSyntax member && model.GetSymbolInfo(member).Symbol is ISymbol s && !s.IsStatic && (s is IFieldSymbol || s is IPropertySymbol)
                    && IsAsset(model.GetTypeInfo(member.Expression).Type))
                    return true;
            return false;
        }

        string AssetWriteRefused(SyntaxNode at, ISymbol symbol, INamedTypeSymbol owner) =>
            RefuseAt(at, "PCS0564", $"`{owner.Name}.{symbol.Name}` is an asset field, so it's read-only. Copy it to your own field first: `{symbol.Name} = {Lower(owner.Name)}.{symbol.Name};`");
    }
}

using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using NUnit.Framework;

namespace RebalancedCrests.Tests;

/// <summary>
/// The custom menu is meant for other mods too, so nothing in its namespace may use the rest of this mod.
/// </summary>
public class MenuIndependenceTests
{
    private const string MenuNamespace = "RebalancedCrests.Menu";

    [Test]
    public void TheMenuUsesNothingElseOfThisMod()
    {
        using var module = ModuleDefinition.ReadModule(typeof(RebalancedCrests).Assembly.Location);
        var menu = module.Types.Where(type => type.Namespace == MenuNamespace).SelectMany(WithNested).ToList();

        var foreign = menu.SelectMany(type => Used(type).Where(IsForeign).Select(used => $"{type.FullName} uses {used.FullName}"));

        Assert.That(menu, Has.Count.GreaterThan(10));
        Assert.That(foreign.Distinct(), Is.Empty);
    }

    private static bool IsForeign(TypeReference type)
    {
        var outer = type.GetElementType();
        while (outer.DeclaringType != null)
        {
            outer = outer.DeclaringType;
        }

        return outer.Scope is ModuleDefinition && outer.Namespace.StartsWith("RebalancedCrests") && outer.Namespace != MenuNamespace;
    }

    private static IEnumerable<TypeDefinition> WithNested(TypeDefinition type)
    {
        return new[] { type }.Concat(type.NestedTypes.SelectMany(WithNested));
    }

    private static IEnumerable<TypeReference> Used(TypeDefinition type)
    {
        var instructions = type.Methods.Where(method => method.HasBody).SelectMany(method => method.Body.Instructions);
        return type.Fields.Select(field => field.FieldType)
            .Concat(type.Methods.SelectMany(method => method.Parameters.Select(parameter => parameter.ParameterType).Append(method.ReturnType)))
            .Concat(type.Interfaces.Select(implemented => implemented.InterfaceType))
            .Concat(instructions.Select(Operand))
            .Append(type.BaseType)
            .Where(used => used != null);
    }

    private static TypeReference Operand(Instruction instruction)
    {
        return instruction.Operand as TypeReference ?? (instruction.Operand as MemberReference)?.DeclaringType;
    }
}

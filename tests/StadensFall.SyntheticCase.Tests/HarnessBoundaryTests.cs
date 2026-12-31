using System.Reflection;
using System.Reflection.Emit;
using StadensFall.Application.Commands;
using StadensFall.Core.Archive;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 2.34 (Owner decision 2026-12-30, gate question 1): nothing in the text harness mutates state outside <see cref="GameSession"/>. The check reads the compiled instructions of
/// every method of <see cref="TextHarness"/> (and of its compiler-generated closures) and reports every field, method and constructor it names. The harness may not name any member of
/// a type that holds or changes investigation state (<see cref="StatementLog"/>, <see cref="PlayerKnownStatements"/>, <see cref="InvestigationState"/>, <see cref="SolutionStore"/>) or
/// read the <see cref="SyntheticWorld"/> properties that hand those objects out, and it may not declare a field, parameter or return value of such a type. It follows that every change
/// it makes goes through <see cref="GameSession.Execute{TCommand}"/>. The one deliberate exception is the manual clock (<c>advance</c>), the stand-in for the World_Clock of task 6.x,
/// which is time and not investigation state.
/// <para>
/// A reflection-based technique, approved until task 6.22 (Owner decision 2026-12-30). A positive control proves that the scan finds a violation.
/// </para>
/// </summary>
public sealed class HarnessBoundaryTests
{
    private static readonly Type[] StateTypes =
    [
        typeof(StatementLog),
        typeof(PlayerKnownStatements),
        typeof(InvestigationState),
        typeof(SolutionStore),
        typeof(ISessionMutator),
        typeof(ArchiveContentStore),
    ];

    private static readonly string[] StateGetters =
    [
        "get_" + nameof(SyntheticWorld.Statements),
        "get_" + nameof(SyntheticWorld.KnownStatements),
        "get_" + nameof(SyntheticWorld.Investigation),
        "get_" + nameof(SyntheticWorld.Solution),
        "get_" + nameof(SyntheticWorld.Ids),
        "get_" + nameof(SyntheticWorld.Narratives),
    ];

    private static readonly Dictionary<short, OpCode> OpCodeTable = typeof(System.Reflection.Emit.OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(o => o.Value);

    [Fact]
    public void The_text_harness_names_no_member_that_can_change_statements_known_statements_or_investigation_state()
    {
        var violations = Violations(typeof(TextHarness));

        Assert.Empty(violations);
    }

    [Fact]
    public void The_scan_does_see_the_reads_and_changes_it_forbids_so_the_check_has_teeth()
    {
        var violations = Violations(typeof(Offender));

        Assert.Contains(violations, v => v.Contains("PlayerKnownStatements", StringComparison.Ordinal));
        Assert.Contains(violations, v => v.Contains("get_Statements", StringComparison.Ordinal));
        Assert.Contains(violations, v => v.Contains("InvestigationState", StringComparison.Ordinal));

        // The scan also sees that the harness does reach the session, so it is not scanning nothing.
        var harnessCalls = Referenced(typeof(TextHarness)).Select(m => m.DeclaringType).Distinct().ToList();
        Assert.Contains(typeof(GameSession), harnessCalls);
    }

    [Fact]
    public void The_text_harness_declares_no_field_property_parameter_or_return_value_of_a_state_type()
    {
        // The harness exposes the world (tests read from it) but holds and returns no state object of its own.
        var members = typeof(TextHarness).GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
        foreach (var member in members)
        {
            foreach (var type in TypesOf(member))
            {
                Assert.DoesNotContain(type, StateTypes);
            }
        }
    }

    private static IEnumerable<Type> TypesOf(MemberInfo member) => member switch
    {
        FieldInfo f => [f.FieldType],
        PropertyInfo p => [p.PropertyType],
        MethodBase m => m.GetParameters().Select(p => p.ParameterType).Concat(m is MethodInfo mi ? [mi.ReturnType] : []),
        _ => [],
    };

    private static List<string> Violations(Type type) =>
        [.. Referenced(type)
            .Where(m => m.DeclaringType is { } declaring
                && (StateTypes.Contains(declaring)
                    || (declaring == typeof(SyntheticWorld) && StateGetters.Contains(m.Name, StringComparer.Ordinal))))
            .Select(m => $"{m.DeclaringType!.Name}.{m.Name}")
            .Distinct()
            .Order()];

    /// <summary>Every field, method and constructor that the instructions of the type and of its nested types name.</summary>
    private static IEnumerable<MemberInfo> Referenced(Type type)
    {
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var method in type.GetMethods(All).Cast<MethodBase>().Concat(type.GetConstructors(All)))
        {
            foreach (var member in Referenced(method))
            {
                yield return member;
            }
        }

        foreach (var nested in type.GetNestedTypes(All))
        {
            foreach (var member in Referenced(nested))
            {
                yield return member;
            }
        }
    }

    private static IEnumerable<MemberInfo> Referenced(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null)
        {
            yield break;
        }

        var typeArguments = method.DeclaringType is { IsGenericType: true } ? method.DeclaringType.GetGenericArguments() : null;
        var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        var position = 0;
        while (position < il.Length)
        {
            short code = il[position++];
            if (code == 0xFE)
            {
                code = (short)(0xFE00 | il[position++]);
            }

            var op = OpCodeTable[code];
            var size = op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, position)),
                _ => 4,
            };

            if (op.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineTok)
            {
                MemberInfo? member = null;
                try
                {
                    member = method.Module.ResolveMember(BitConverter.ToInt32(il, position), typeArguments, methodArguments);
                }
                catch (ArgumentException)
                {
                    // A token that does not name a member (for example a generic parameter) is not a reference to a state type.
                }

                if (member is not null)
                {
                    yield return member;
                }
            }

            position += size;
        }
    }

    /// <summary>The positive control: a class that does what the harness must not do.</summary>
    private static class Offender
    {
        public static int Read(SyntheticWorld world) => world.Statements.Count;

        public static void Learn(SyntheticWorld world, StatementId id) => world.KnownStatements.Learn(id);

        public static int Records(SyntheticWorld world) => world.Investigation.Records.Count();
    }
}

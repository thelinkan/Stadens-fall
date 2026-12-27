using StadensFall.Content.Behaviour;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>Typed conditions, triggers and effects (R21.1, R21.2). The descriptors below are test fixtures: the engine registers none by default.</summary>
public class BehaviourTests
{
    private static BehaviourTypeDescriptor Descriptor(BehaviourCategory category, string name, string properties = "\"amount\":{\"type\":\"integer\",\"minimum\":1,\"maximum\":10}", string required = "[\"amount\"]") =>
        new(category, name,
            "{\"$schema\":\"https://json-schema.org/draft/2020-12/schema\",\"$id\":\"" + BehaviourRegistry.SchemaIdOf(category, name) + "\","
            + "\"type\":\"object\",\"additionalProperties\":false,\"required\":" + required + ",\"properties\":{" + properties + "}}");

    private static BehaviourRegistry Registry() => new BehaviourRegistry()
        .Register(Descriptor(BehaviourCategory.Condition, "test_condition"))
        .Register(Descriptor(BehaviourCategory.Trigger, "test_trigger"))
        .Register(Descriptor(BehaviourCategory.Effect, "test_effect"))
        .Register(Descriptor(BehaviourCategory.Effect, "test_noop", properties: string.Empty, required: "[]"));

    private static BehaviourParseResult Parse(BehaviourRegistry registry, BehaviourCategory category, string json) =>
        registry.Parse(category, TestSupport.Parse(json), new DiagnosticLocation("test:pkg/x", 1, "definitions/a.json", "/definitions/0/on_start"));

    [Fact]
    public void A_registered_behaviour_with_valid_parameters_parses_to_the_typed_class_of_its_category()
    {
        var registry = Registry();
        Assert.IsType<TypedCondition>(Parse(registry, BehaviourCategory.Condition, """{"type":"test_condition","parameters":{"amount":3}}""").Behaviour);
        Assert.IsType<TypedTrigger>(Parse(registry, BehaviourCategory.Trigger, """{"type":"test_trigger","parameters":{"amount":3}}""").Behaviour);
        var effect = Assert.IsType<TypedEffect>(Parse(registry, BehaviourCategory.Effect, """{"type":"test_effect","parameters":{"amount":10}}""").Behaviour);
        Assert.Equal(("test_effect", BehaviourCategory.Effect), (effect.Type, effect.Category));
        Assert.True(Parse(registry, BehaviourCategory.Effect, """{"type":"test_noop","parameters":{}}""").Succeeded);
    }

    [Fact]
    public void An_unknown_type_or_a_type_of_another_category_is_a_diagnostic_because_content_cannot_define_code()
    {
        var registry = Registry();
        var unknown = Parse(registry, BehaviourCategory.Condition, """{"type":"run_script","parameters":{}}""");
        Assert.Null(unknown.Behaviour);
        var diagnostic = Assert.Single(unknown.Diagnostics);
        Assert.Equal((DiagnosticCodes.SchemaViolation, "/definitions/0/on_start/type"), (diagnostic.Code, diagnostic.Subject.Pointer));
        Assert.Contains("Content cannot define code", diagnostic.Message, StringComparison.Ordinal);

        Assert.False(Parse(registry, BehaviourCategory.Condition, """{"type":"test_effect","parameters":{"amount":1}}""").Succeeded);
    }

    [Fact]
    public void Parameters_are_validated_against_the_registered_schema_with_a_pointer_into_the_definition()
    {
        var registry = Registry();
        var tooBig = Parse(registry, BehaviourCategory.Effect, """{"type":"test_effect","parameters":{"amount":11}}""");
        Assert.Contains(tooBig.Diagnostics, d => d.Subject.Pointer == "/definitions/0/on_start/parameters/amount" && d.Message.StartsWith("maximum", StringComparison.Ordinal));

        var unknownParameter = Parse(registry, BehaviourCategory.Effect, """{"type":"test_effect","parameters":{"amount":1,"script":"x"}}""");
        Assert.Contains(unknownParameter.Diagnostics, d => d.Subject.Pointer == "/definitions/0/on_start/parameters/script");

        var missing = Parse(registry, BehaviourCategory.Effect, """{"type":"test_effect","parameters":{}}""");
        Assert.Contains(missing.Diagnostics, d => d.Message.StartsWith("required", StringComparison.Ordinal));
    }

    [Fact]
    public void The_form_is_exactly_type_and_parameters()
    {
        var registry = Registry();
        Assert.Contains(Parse(registry, BehaviourCategory.Effect, """{"type":"test_noop","parameters":{},"code":"x"}""").Diagnostics, d => d.Code == DiagnosticCodes.SchemaNullOrUnknownMember);
        Assert.False(Parse(registry, BehaviourCategory.Effect, """{"type":"test_noop"}""").Succeeded);
        Assert.False(Parse(registry, BehaviourCategory.Effect, """{"parameters":{}}""").Succeeded);
        var notObject = registry.Parse(BehaviourCategory.Effect, new ContentJsonString("x"), DiagnosticLocation.None);
        Assert.False(notObject.Succeeded);
    }

    [Fact]
    public void Registration_rejects_names_schemas_and_duplicates_that_would_open_a_hole()
    {
        var registry = new BehaviourRegistry();
        Assert.Throws<ArgumentException>(() => registry.Register(Descriptor(BehaviourCategory.Effect, "Bad-Name")));
        Assert.Throws<ArgumentException>(() => registry.Register(new BehaviourTypeDescriptor(BehaviourCategory.Effect, "open", """{"$schema":"https://json-schema.org/draft/2020-12/schema","$id":"urn:stadensfall:content:v1:behaviour:effect:open","type":"object","additionalProperties":true}""")));
        Assert.Throws<ArgumentException>(() => registry.Register(new BehaviourTypeDescriptor(BehaviourCategory.Effect, "wrong_id", """{"$schema":"https://json-schema.org/draft/2020-12/schema","$id":"urn:stadensfall:content:v1:other","type":"object","additionalProperties":false}""")));
        Assert.Throws<ArgumentException>(() => registry.Register(new BehaviourTypeDescriptor(BehaviourCategory.Effect, "remote", """{"$schema":"https://json-schema.org/draft/2020-12/schema","$id":"urn:stadensfall:content:v1:behaviour:effect:remote","type":"object","additionalProperties":false,"properties":{"a":{"$ref":"https://example.com/a.json"}}}""")));
        registry.Register(Descriptor(BehaviourCategory.Effect, "once"));
        Assert.Throws<ArgumentException>(() => registry.Register(Descriptor(BehaviourCategory.Effect, "once")));
    }

    [Fact]
    public void A_new_registry_has_no_behaviours_so_nothing_is_invented_by_the_engine_project()
    {
        Assert.Empty(new BehaviourRegistry().Descriptors);
    }

    [Fact]
    public void Typed_behaviours_hold_data_only_never_delegates_or_code()
    {
        foreach (var type in new[] { typeof(TypedBehaviour), typeof(TypedCondition), typeof(TypedTrigger), typeof(TypedEffect), typeof(BehaviourTypeDescriptor) })
        {
            var members = type.GetProperties().Select(p => p.PropertyType).Concat(type.GetFields().Select(f => f.FieldType));
            Assert.DoesNotContain(members, t => typeof(Delegate).IsAssignableFrom(t));
        }
    }
}

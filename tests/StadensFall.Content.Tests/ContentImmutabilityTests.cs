using StadensFall.Content.Json;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// M01 post-gate review (2026-12-30), mutable-state review: the types documented as immutable (ContentJsonValue) or as the verified, sorted
/// result of loading (LoadedPackage) must not hand out collections that a caller can cast back to a list and change.
/// </summary>
public class ContentImmutabilityTests
{
    private static void AssertNotMutable<T>(IReadOnlyList<T> exposed)
    {
        Assert.False(exposed is List<T>, "The exposed collection is a List<T> that a caller can cast back and change.");
        Assert.False(exposed is T[], "The exposed collection is an array that a caller can cast back and change.");
        if (exposed is ICollection<T> collection)
        {
            Assert.True(collection.IsReadOnly, "The exposed collection reports that it can be changed.");
        }
    }

    [Fact]
    public void A_json_object_cannot_be_changed_through_its_members_or_through_the_list_it_was_built_from()
    {
        var input = new List<KeyValuePair<string, ContentJsonValue>> { new("a", new ContentJsonString("x")) };
        var obj = new ContentJsonObject(input);
        input.Add(new("b", new ContentJsonString("y")));
        Assert.Single(obj.Members);
        Assert.Null(obj.Get("b"));
        AssertNotMutable(obj.Members);
    }

    [Fact]
    public void A_json_array_cannot_be_changed_through_its_items_or_through_the_list_it_was_built_from()
    {
        var input = new List<ContentJsonValue> { new ContentJsonString("x") };
        var array = new ContentJsonArray(input);
        input.Add(new ContentJsonString("y"));
        Assert.Single(array.Items);
        AssertNotMutable(array.Items);
    }

    [Fact]
    public void A_loaded_package_exposes_no_collection_that_a_caller_can_change()
    {
        var package = TestSupport.Loader().Load(TestSupport.CopyDirectory(TestSupport.FixtureDirectory("valid-mystery"))).Package!;
        AssertNotMutable(package.Definitions);
        AssertNotMutable(package.Documents);
        AssertNotMutable(package.Resources);
        foreach (var document in package.Documents)
        {
            AssertNotMutable(document.Definitions);
        }
    }
}

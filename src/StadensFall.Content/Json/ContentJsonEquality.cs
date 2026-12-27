namespace StadensFall.Content.Json;

/// <summary>
/// Semantic equality of content JSON (contracts 5.4): member order is ignored, numbers compare by <see cref="decimal"/> value
/// (<c>1.5</c> equals <c>1.50</c>), arrays compare element by element in order. Set-array comparison needs the schema and belongs to task 2.11.
/// </summary>
public static class ContentJsonEquality
{
    public static bool SemanticallyEqual(ContentJsonValue left, ContentJsonValue right)
    {
        switch (left)
        {
            case ContentJsonObject a when right is ContentJsonObject b:
                return a.Members.Count == b.Members.Count
                    && a.Members.All(m => b.TryGet(m.Key, out var other) && SemanticallyEqual(m.Value, other));
            case ContentJsonArray a when right is ContentJsonArray b:
                return a.Items.Count == b.Items.Count && a.Items.Zip(b.Items).All(p => SemanticallyEqual(p.First, p.Second));
            case ContentJsonString a when right is ContentJsonString b:
                return string.Equals(a.Value, b.Value, StringComparison.Ordinal);
            case ContentJsonNumber a when right is ContentJsonNumber b:
                return a.AsDecimal() == b.AsDecimal();
            case ContentJsonBoolean a when right is ContentJsonBoolean b:
                return a.Value == b.Value;
            default:
                return false;
        }
    }
}

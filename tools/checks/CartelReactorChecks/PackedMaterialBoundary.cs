using System;
using CorpPresence;

// Mirrors the optional game API used by the two crusher fixtures.
internal static class ModReflect
{
    internal static Type FindType(string name) =>
        name == "MaterialCompactorHelper" ? typeof(PackedMaterialBoundary) : null;

    internal static T StaticMethod<T>(Type type, string name) where T : Delegate =>
        (T)type.GetMethod(name).CreateDelegate(typeof(T));
}

internal static class PackedMaterialBoundary
{
    private const string Count = "COMPACTED_MATERIAL_COUNT_INT";

    public static int UnitsOf(GameItem item, string material) =>
        item.identifier == "compacted_" + material && item.IsTag("COMPACTED_MATERIAL_TAG")
            ? Math.Clamp(item.GetTagReadonly(Count).GetInt(), 1, 20) : 0;

    public static long ConsumeUnit(GameItem item)
    {
        int count = item.GetTagReadonly(Count).GetInt();
        if (count == 1) item.Destroy();
        else item.ModifyTag(Count, t => t.Enable().SetInt(count - 1));
        return 0;
    }
}

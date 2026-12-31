<!-- Written by the framework's docs tool from its shared page scriptable-objects.md: edit that page and write it again, not this file. -->

# Read-only data assets

What a weapon costs, how fast a machine runs, which prefab a spell makes: numbers a designer sets once, in an asset. Simulated
code reads them straight from it. When purr builds the game, each asset is baked into read-only data the match holds, the
same on every machine.

```csharp
[CreateAssetMenu(menuName = "Game/Machine Spec")]
public class MachineSpec : ScriptableObject
{
    public float baseSpeed = 6f;
    public int maxCharge = 12;
    public string label = "Kiln-Mk4";
    public float[] tierMultipliers = { 1f, 1.5f, 2.25f, 3f };
    public MachineSpec next;

    public float SpeedAt(int tier) => baseSpeed * tierMultipliers[Mathf.Clamp(tier, 0, tierMultipliers.Length - 1)];
}
```

Make one with **Assets > Create > Game > Machine Spec**, and a simulated class holds it in a field, set in the Inspector:

```csharp
public class Forge : SimulatedIdentity
{
    public MachineSpec spec;
    public int tier;
    public float effectiveSpeed;

    [Simulate]
    void Step()
    {
        if (spec == null) return;
        effectiveSpeed = spec.SpeedAt(tier);
    }

    [Command, WithOwnership]
    void Upgrade()
    {
        if (spec != null && spec.next != null) spec = spec.next;
    }
}
```

- **Which asset a field holds is the match's**: it can be changed, sent in a command, kept in a list and compared. A view reads
  the same field and gets the project's own asset, with its icon and its sounds.
- **What an asset has is read-only**: a simulated method that changes one is refused. What changes as the match runs goes in a
  field of your own.

- **Field types**: numbers and `bool`, `string`, Unity's vectors, quaternions and colors, enums, nested `[Serializable]`
  structs, arrays (`float[]`, `int[]`), prefabs, and references to other `ScriptableObject` assets.
- **Null checks**: you can check whether the asset reference itself is set (`if (spec == null) return;`). An array field of a
  baked asset is never null: read `spec.tierMultipliers.Length` directly instead of checking `spec.tierMultipliers != null`.

## Subassets and asset families

An asset can point to another object in the same text-serialized `.asset` file. References use the file's GUID and the
object's signed local file ID, so siblings can share a name. A local reference without a GUID stays in that file and
`fileID: 0` means null. The bake orders rows by GUID and then numeric local ID, independently of YAML document order.

For a mix of asset types, declare an abstract `Card : ScriptableObject` and sealed classes such as `Spark : Card` and
`Guard : Card`. Store `Card`, `Card[]` or `List<Card>`. Read shared fields directly and use a checked pattern such as
`if (card is Spark spark) score += spark.damage;` for a specific class. A match keeps one row per asset, including
inherited serialized fields. Its concrete script determines the type test. A view gets the original project object.

- Keep the whole family in one assembly. Each concrete script needs its own matching file. Use one level of inheritance,
  non-generic classes and no `[Dev]` on the root or variants. Tile classes keep their separate rules.
- Use distinct serialized field names across the family. The bake reserves `name` and `purrClass`. A serialized key,
  including a `[FormerlySerializedAs]` name, must identify a single field in each concrete class.
- Use non-virtual methods and properties. Virtual dispatch, derived storage types, downcasts and `as` are refused.
  Iterate over the root type and test each element inside the loop. Use fields in family property patterns. Read a
  computed property into a local before matching it. Equality compares rows, so use a named method for value comparisons.
  Row numbers and class tags belong to one build. Assemblies with asset families write
  version 2 of the editor's identity facts. Use a matching native `purr` tool. It also reads version 1.

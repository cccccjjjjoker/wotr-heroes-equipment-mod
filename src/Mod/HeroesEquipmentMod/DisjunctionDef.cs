using System.Collections.Generic;
using Kingmaker.Blueprints;
using Newtonsoft.Json.Linq;

namespace HeroesEquipmentMod;

internal sealed class DisjunctionDef
{
    public string Guid;

    public BlueprintGuid FactGuid;

    public string TttGuid;

    public readonly List<string> TttAssemblies = new List<string>();

    public int Stage = 5;

    public string Resource;

    public bool EnemyOnly;

    public string NameKey;

    public string DescKey;

    public JArray Patch = new JArray();

    public bool Failed;
}

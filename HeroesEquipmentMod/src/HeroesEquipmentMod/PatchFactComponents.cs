using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Kingmaker.EntitySystem;

namespace HeroesWeaponVisuals
{
    /// <summary>
    /// 存档兜底补丁。
    ///
    /// Kingmaker.EntitySystem.EntityFact 里把组件列表暴露成
    ///     Components.ToDictionary(i =&gt; i.SourceBlueprintComponentName, i =&gt; i)   // 属性名 "Components"
    /// 供 Newtonsoft 序列化；而 SourceBlueprintComponentName 直接取自 BlueprintComponent.name。
    /// 只要有一个蓝图组件没写 name（原生蓝图 3000 抽样 1805 个组件全部有 name，我们的生成器漏过
    /// 1151 个），这个 ToDictionary 就会抛 “Value cannot be null. Parameter name: key”，
    /// 存档线程里 JsonUtility.SceneEntitiesStateConverter.WriteJson 随即整单失败 —— 游戏里表现为
    /// 保存时 saving error，磁盘上不会留下存档。
    ///
    /// 数据已经在 0.1.12c 里补齐（work/tools/fix_component_names.py），这个前缀是运行期兜底：
    /// 万一还有组件漏名，就给一个唯一名（同一 fact 内不重复），保证存档能落地。
    /// </summary>
    [HarmonyPatch]
    internal static class PatchFactComponents
    {
        private static MethodBase TargetMethod()
            => AccessTools.PropertyGetter(typeof(EntityFact), "ComponentsDictionary");

        private static bool Prefix(EntityFact __instance, ref Dictionary<string, EntityFactComponent> __result)
        {
            List<EntityFactComponent> components = __instance.Components;
            var dict = new Dictionary<string, EntityFactComponent>(components.Count);
            for (int i = 0; i < components.Count; i++)
            {
                EntityFactComponent component = components[i];
                if (component == null)
                    continue;

                string key = component.SourceBlueprintComponentName;
                if (key == null)
                {
                    key = "$" + component.GetType().Name + "$" + Guid.NewGuid().ToString();
                    component.SetSourceBlueprintComponentName(key);
                    if (Bootstrap.Log != null && Bootstrap.NamelessComponents < 5)
                    {
                        Bootstrap.NamelessComponents++;
                        Bootstrap.Log.Log($"[visuals] fact component without a blueprint name repaired: "
                                          + $"{__instance.Blueprint?.name}/{component.GetType().Name} -> {key}");
                    }
                }

                if (dict.ContainsKey(key))
                    continue; // 同名重复：宁可在字典里丢一条，也不要让 ToDictionary 抛异常

                dict[key] = component;
            }

            __result = dict;
            return false;
        }
    }
}
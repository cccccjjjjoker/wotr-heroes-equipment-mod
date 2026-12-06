# -*- coding: utf-8 -*-
"""在设计文档 §5 前插入「5.0 文案已承诺、机制未接」一节（原子写）。"""
import io
import os
import sys

P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "export_design_doc.py")

PROMISE_GAP = u'''PROMISE_GAP = u"""### 5.0 文案已承诺、机制未接（玩家可见落差）

> 这一节是本轮盘点最需要盯的地方：**游戏内文本已经把效果写给玩家看了，蓝图侧只到位一半甚至没到位**。
> 判据不是笔记里的 todo，而是把生成出来的蓝图拆开看组件类型（`grep -o '"\\$type": "[^"]*"' blueprints/…`）。
> 排期时按"已发布的承诺"对待：要么尽快实装，要么先把文案改回保守表述。

| 件 | 游戏内文案原句 | 蓝图实况（可核实） | 差额 |
|---|---|---|---|
| 冥界手杖 | 凡以此杖施展的法术都自动附带顽强效果。 | `specials.py` 的 `greater_persistent_metamagic` 分支只做 `AddFacts(PersistentSpellFeat)`，即把「顽强法术」专长挂给持用者 | 文案说"自动"，实际是"送专长"：要自己勾选，且照常 +2 环 |
| 桑德罗法杖 | 凡以此杖施展的法术都自动附带极效效果。 | 同上，`AddFacts(MaximizeSpellFeat)` | 同上，照常 +2 环 |
| 悲歌法杖 | 凡以此杖施展的法术都自动附带延时效果。 | 同上，`AddFacts(ExtendSpellFeat)` | 同上，照常 +1 环 |
| 亚莎八重法杖 | 凡以此杖施展的法术都自动附带强效与极效效果。 | 同上，`AddFacts(EmpowerSpellFeat, MaximizeSpellFeat)` | 同上，照常升环；文案还写了"同发"，实际是两个独立专长 |
| 雷鸣法杖 | 以此杖造成的电击伤害无视敌人的抗性与免疫，持用者能以自由动作把火焰、寒冷、酸液与音波伤害转为电击伤害。 | `element_toggle_electric` 克隆 `StormlordsResolveBuff`（转电开关在）；**没有任何"无视抗性/免疫"组件**，音波描述符只落在伤害加成上 | 转电有；穿透抗性没有；"音波伤害也能转"没有（仅火焰/寒冷/酸液按原版开关） |
| 灵魂掠夺法杖 | ……该环无空槽或已达上限时改判「免费施放一次该环法术」。 | `SoulreaverRefund.TryBand` 逐环试，全部失败就 `return false` 放弃；没有免费施放分支；`specials.py` 侧 `spell_slot_refund` 直接 `blocked("无对应原生实现")` | 缺"无空槽 → 免费施放一次" |
| 天界法杖 | 30 尺内的友军（连同持用者）在防御等级与所有豁免检定上获得 +3 崇圣加值。 | `staff-of-heaven_Feature_T1` 只有 `AddStatBonus` 与 `IncreaseSpellSchoolCasterLevel` | 友军灵光全缺 |
| 桑德罗斗篷 | 使持用者施展具有心智描述符的法术时，其法术穿透提高 3。亡灵血承法术的施法距离提高一倍。 | `cloak-of-sandro_Feature_T1` 只有 `IncreaseSpellSchoolDC` | 法穿 +3 与施法距离翻倍全缺；文案写"施法距离"、`spec` 备注写"范围"，口径也要统一 |

**处置建议（按性价比排序）**：

1. 先做**超魔子系统**（一个 buff 载体同时解决冥界/桑德罗/悲歌/亚莎四把杖的"自动附带"）——参照原生 `Items/Rods/MetamagicRodMasterpiece` 的 `MetamagicRodMechanics`，`MaxSpellLevel = 10`，把 `m_AbilitiesWhiteList` 按“该杖白名单”填，做到"施法时自动生效、不额外升环"。
2. 雷鸣补"无视电抗/免疫"（原生有 `AscendantElementElectricity` 同一效果的组件写法可参考），并把文案里的"音波"要么实装、要么删掉。
3. 天界灵光的成本最高（`AreaEffectEntity` + 进出范围刷新），可以先把文案改成"持用者本人"再择期实装。
4. 斗篷的两条要么补组件（法穿用 `SpellPenetration` 系、距离用 `IncreaseSpellRange` 系），要么把文案收回到只写法术 DC。

---

"""


def main():
    with io.open(P, "r", encoding="utf-8", newline="") as f:
        src = f.read()
    if "PROMISE_GAP" in src:
        print("already patched")
        return 0
    # 1) 在 PENDING_MANUAL 之前插入常量
    anchor = u'PENDING_MANUAL = u"""### 5.2 逐件待实装'
    assert src.count(anchor) == 1, "anchor PENDING_MANUAL not found once"
    src = src.replace(anchor, PROMISE_GAP + anchor)

    # 2) 在 §5 标题与裁决来源之后、5.1 之前插入渲染调用
    anchor2 = u'        parts.append(u"> 口径来源：`outputs/%s`（状态列以该表为准）。\\n" % ruling_name)\n'
    assert src.count(anchor2) == 1, "anchor ruling source not found once"
    src = src.replace(anchor2, anchor2 + u"    parts.append(PROMISE_GAP)\n")

    tmp = P + ".tmp"
    with io.open(tmp, "w", encoding="utf-8", newline="") as f:
        f.write(src)
    os.replace(tmp, P)

    with io.open(P, "r", encoding="utf-8") as f:
        back = f.read()
    assert "PROMISE_GAP = u\"\"\"### 5.0" in back, "constant missing after write"
    assert "    parts.append(PROMISE_GAP)" in back, "render call missing after write"
    print("patched export_design_doc.py, %d bytes" % len(back.encode("utf-8")))
    return 0


if __name__ == "__main__":
    sys.exit(main())
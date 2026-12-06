# -*- coding: utf-8 -*-
"""导出武器设计文档（0.1.12t）。

数据来源全部取自本工程与设计裁决表：
  tools/gen/spec.py                                  —— 设计层字段 + notes/SCORE_TODO（未实装标记）
  data/localization.json                             —— 最终中文文案（name/desc/flavor/tierN.desc）
  outputs/正义之怒-英雄无敌Mod-法杖效果与裁决表-v5-*.xlsx  —— 裁决口径与状态（已讨论、部分待实装）
输出：outputs/正义之怒-英雄无敌装备Mod-武器设计文档-0.1.12t.md

只读，不修改任何蓝图或文案。重跑可覆盖。
"""
import glob
import io
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))            # 活动树根
WORKSPACE = os.path.dirname(os.path.dirname(ROOT))       # new-chat-3
sys.path.insert(0, HERE)

import spec  # noqa: E402

VERSION = "0.1.12t"
OUT = os.path.join(WORKSPACE, "outputs",
                   u"正义之怒-英雄无敌装备Mod-武器设计文档-%s.md" % VERSION)
RULING_GLOB = os.path.join(WORKSPACE, "outputs",
                           u"正义之怒-英雄无敌Mod-法杖效果与裁决表-v5-*.xlsx")

PATH_CN = {
    "Angel": u"天使", "Aeon": u"永序", "Lich": u"巫妖", "Azata": u"阿扎塔",
    "Demon": u"恶魔", "GoldDragon": u"金龙", "Trickster": u"诡术师",
    "Legend": u"传奇", "Swarm": u"虫群", "Devil": u"魔鬼",
}
KIND_CN = {"staff": u"法杖", "melee": u"近战武器", "equipment": u"装备"}
ORDER = [u"序章", u"第一章", u"第二章", u"第三章", u"其他"]

PENDING_WORDS = (u"留待", u"待实装", u"未实装", u"暂缓", u"待定", u"见 todo")


# ---------------------------------------------------------------- data access
def load_loc():
    with io.open(os.path.join(ROOT, "data", "localization.json"), encoding="utf-8") as f:
        data = json.load(f)["LocalizedStrings"]
    return {x["SimpleName"]: (x.get("zhCN") or "") for x in data}


def plain(text):
    text = re.sub(r"\{g\|[^}]*\}", "", text or "")
    return text.replace("{/g}", "").replace("\r\n", "\n").strip()


def chapter(it):
    return spec.SHOP_CHAPTER.get(it.get("shop") or "", u"其他")


def fmt_gold(v):
    return "{:,}".format(v) if isinstance(v, int) else str(v)


def read_rulings():
    """读裁决表：返回 (口径行, 风险行, 文件名)。缺 openpyxl 时返回空。"""
    paths = sorted(glob.glob(RULING_GLOB))
    if not paths:
        return [], [], u""
    try:
        import openpyxl
    except ImportError:
        return [], [], os.path.basename(paths[-1])
    wb = openpyxl.load_workbook(paths[-1], data_only=True)
    rulings, risks = [], []
    ws = wb[u"1·裁决与落地口径"]
    for r in ws.iter_rows(min_row=5, max_row=ws.max_row, values_only=True):
        cells = [plain(str(c)) if c is not None else u"" for c in r]
        if cells[0] and cells[1]:
            rulings.append({"no": cells[0], "topic": cells[1], "how": cells[2],
                            "why": cells[3], "status": cells[4]})
    ws = wb[u"4·未定项与风险"]
    for r in ws.iter_rows(min_row=5, max_row=ws.max_row, values_only=True):
        cells = [plain(str(c)) if c is not None else u"" for c in r]
        if cells[0] and cells[1]:
            risks.append({"no": cells[0], "item": cells[1], "note": cells[2], "affects": cells[3]})
    return rulings, risks, os.path.basename(paths[-1])


def pending_of(it):
    """该件当前未实装/待定的点。"""
    slug = it["slug"]
    out = []
    todo = getattr(spec, "SCORE_TODO", {}).get(slug)
    if todo:
        out.append(todo)
    for n in (it.get("notes") or []):
        if any(w in n for w in PENDING_WORDS):
            out.append(n)
    return out


# ---------------------------------------------------------------- markdown
HEADER = u"""# 正义之怒「英雄无敌装备 Mod」武器设计文档（{ver}）

> 数据基准：`work/heroes-equipment-mod-0.1.12-models/`（Info.json = {ver}）。
> 逐件描述由 `tools/gen/export_design_doc.py` 从 `spec.py` 与 `data/localization.json` 直接生成，
> 与游戏内文案完全一致（已去 glossary 标签）；设计意图、待实装清单为手写。
> 配套：`outputs/正义之怒-英雄无敌装备Mod-交接-{ver}.md`（工程）、`outputs/正义之怒-英雄无敌装备Mod-踩坑与故障档案-{ver}.md`（事故）。

**本文档同时收录"讨论定案但尚未实装"的部分**（第 6 章）：设计表里已经拍过口径、写了落地做法，
但因为缺少原生机制支点（超魔子系统、施法成功钩子、友军灵光模板等）还没有接进蓝图的，全部列出，
并标明阻塞点与落点。接手的人不需要重新翻对话记录。

---

## 1. 设计目标

1. **每件都有身份**：37 件全部来自英雄无敌六代器物，每件必须有一个"别人给不了"的机制，
   不做纯数值堆叠。数值只负责不掉队，机制负责"为什么带它"。
2. **成长可见**：五阶觉醒，阶位固定在角色 1/5/9/13/17 级，**后一阶包含前一阶的全部益处**，
   拿到就能用，不需要等某一级才"解锁完整形态"。
3. **原生口吻**：描述按游戏原生 item 的写法组织（短句、分号、术语走 glossary），
   不出现"本 mod""平衡性""既不提高环位"这类元信息。
4. **零专长税**：类型改造后自动授予擅长（`AddProficiencies`），不为一件传奇武器多点一个专长。
5. **不做假选择**：固定件（泰坦三叉戟、矮人弩、暗影斧头、天界法杖、桑德罗斗篷）不设成长，
   直接给终局强度，明确"这就是它的形态"。

---

## 2. 阶位与成长曲线

| 阶 | 觉醒等级 | 设计意图 |
|---|---|---|
| I | 1 级 | 立住身份：签名机制的最小可用版 |
| II | 5 级 | 补一项防御/抗性，开始吃住第一章的伤害类型 |
| III | 9 级 | 主力输出或控制成型（第二章中段） |
| IV | 13 级 | 质变：解除限制、增加次数、加穿透 |
| V | 17 级 | 终局形态（第三章），允许给唯一性效果 |

### 2.1 增强加值

- **近战**：随阶成长，I 阶 +1 → V 阶 +5，符合原生传奇武器曲线。
- **法杖**：**各阶固定 +5**（0.1.12p 起）。理由：①法杖价值在穿透/DC/CL，命中加值只是防打空的兜底；
  ②标题去 `+N` 后，若法杖加值逐阶变化，玩家会在 5/9/13 级看到同一件东西"数字倒退"的错觉。

### 2.2 类型改造与一阶补偿（0.1.12o / 0.1.12p）

部分六代模型是弯刀/刺剑形态，与原始 `wtype` 不符；按模型重定类型后**伤害骰会变**，故在 I 阶补偿：

| 件 | 原类型 | 现类型 | I 阶补偿 |
|---|---|---|---|
| 天使联盟 Angelic Alliance | 巨剑 | 穿甲剑 Estoc（母本 `StandardEstoc`，附赠擅长） | 保留横扫 + 擅长 |
| 束缚之刃 Blade of Binding | 长剑 | 弯刀 Scimitar | 机制不变（束缚为主） |
| 切肉刀 Malathua Cleaver | 长剑 | 弯刀 Scimitar | 重击倍率 +1 |
| 刺客之刃 Assassin's Blade | 短剑 | 弯刀 Scimitar | 偷袭向机制不变 |
| 完美软剑 Perfect Silksword | 长剑 | 弯刀 Scimitar | 武器伤害 +2 |
| 麒麟软剑 Silksword of the Kirin | 长剑 | 弯刀 Scimitar | 武器伤害 +2 |

> 原版**没有** `EstocPlus5`，天使联盟只能用白板 `StandardEstoc` 当外壳，代价是母本无图标，
> `emit.py` 用 `_FALLBACK_ICON` 借同 kind 的原生图标兜底。

---

## 3. 三条产品线

### 3.1 法杖（16 件）

- **神术杖**（悲歌、水晶玫瑰）：感知/魅力洞察 + 学派 CL，服务牧师/先知/德鲁伊。
- **奥术杖**（冥界、湮灭、无名、萨-阿格瑞斯、净化、潮汐、雷鸣、龙骨、巴图图腾、乌尔加什之意）：
  DC/穿透/施法者等级，服务法师/术士/女巫。
- **道途杖**（亚莎八重、灵魂掠夺、桑德罗）：道途资源或跨道途能力，服务神话道途玩法。

道途共鸣（`resonance`）按神话阶 3/4/5 逐级放开；无对应道途时只保留基础效果，
不会给出"吃不到的资源"。

### 3.2 近战（20 件）

| 档位 | 章节 | 件数 | 设计口径 |
|---|---|---|---|
| 早期 | 序章 / 第一章 | 8 | I 阶就能打，靠一个轻机制（+AC、+命中、小额外伤害）站住 |
| 中期 | 第一章后半 / 第二章 | 9 | 条件触发（首击、包夹、重击）+ 抗性 |
| 后期 | 第三章 | 3 | 终局件：倍率、额外骰、自由动作 |

I 阶两条基线（0.1.11h 定稿）：单手/长剑给 AC 或攻击加值，双手给横扫
（`ContextActionOnRandomTargetsAround`）——要么每击处理多个目标，要么每击更准，不做纯 `+damage`。

### 3.3 固定件（5 件）

| 件 | 类型 | 定位 |
|---|---|---|
| 泰坦三叉戟 Titan Trident | 三叉戟 | 推撞/远程投掷流的终局长杆 |
| 矮人弩 Dwarven Crossbow | 重弩 | 唯一远程件 |
| 暗影斧头 Shadow Axe | 战斧 | 高威胁范围双手斧 |
| 天界法杖 Staff of Heaven | 法杖 | 神术终局杖 |
| 桑德罗斗篷 Cloak of Sandro | 斗篷 | 巫妖主题装备 |

---

## 4. 逐件设计
"""


def item_block(it, loc):
    slug = it["slug"]
    name_cn = plain(loc.get(slug + ".name", "")) or it.get("cn", slug)
    lines = [u"### %s · %s" % (name_cn, it.get("en", ""))]
    lines.append(u"- **类型**：%s（`%s`，母本 `%s`）｜**价格**：%s gp｜**商人**：%s（%s）" % (
        kind_label(it), it.get("wtype") or u"—",
        it.get("donor") or u"—", fmt_gold(it.get("cost")),
        it.get("shop") or u"—", chapter(it)))
    res = it.get("resonance") or {}
    if res:
        lines.append(u"- **道途共鸣**：%s（能力 `%s`，神话阶 %s 起）" % (
            PATH_CN.get(res.get("path"), res.get("path")), res.get("ability"), res.get("tier")))
    flavor = plain(loc.get(slug + ".flavor", ""))
    if flavor:
        lines.append(u"- **风味**：" + flavor)
    if it.get("tiers"):
        lines.append(u"")
        for idx, t in enumerate(it["tiers"], 1):
            st = t.get("stage") or idx
            lv = t.get("level") or spec.TIER_LEVELS[st - 1]
            desc = plain(loc.get("%s.tier%d.desc" % (slug, st), ""))
            lines.append(u"**%s 阶（%s 级）** %s" % (spec.TIER_ROMAN[st - 1], lv, desc))
            lines.append(u"")
    else:
        desc = plain(loc.get(slug + ".desc", ""))
        lines.append(u"")
        lines.append(u"**固定效果**（无阶位成长）")
        lines.append(u"")
        for para in desc.split("\n"):
            if para.strip():
                lines.append(u"> " + para.strip())
        lines.append(u"")
    notes = [n for n in (it.get("notes") or []) if n]
    if notes:
        lines.append(u"- **实现备注**：" + u"；".join(notes))
        lines.append(u"")
    pend = pending_of(it)
    if pend:
        lines.append(u"- ⚠️ **待实装**：" + u"；".join(pend))
        lines.append(u"")
    return u"\n".join(lines)


def section(title, items, loc):
    if not items:
        return u""
    return u"### %s\n\n" % title + u"\n".join(item_block(it, loc) for it in items)


RANGED_TYPES = ("HeavyCrossbow", "LightCrossbow", "Longbow", "Shortbow", "CompositeLongbow",
                "CompositeShortbow")


def kind_label(it):
    if (it.get("wtype") or "") in RANGED_TYPES:
        return u"远程武器"
    return KIND_CN.get(it.get("kind"), it.get("kind"))


PROMISE_MD = os.path.join(HERE, u"design_promise.md")


def promise_gap():
    with io.open(PROMISE_MD, encoding="utf-8") as f:
        body = f.read().rstrip()
    return body + u"\n"


PENDING_MANUAL = u"""### 5.2 逐件待实装（设计已定，蓝图未接）

> 依据：冥界顽强＝裁决表 1·裁决 #6；悲歌延时＝裁决表 4·风险 #9；雷鸣转电＝裁决 #4；灵魂掠夺回槽＝裁决 #5；亚莎超魔＝裁决 #2；湮灭道途资源＝裁决 #1；桑德罗极效＝设计表 3（V 阶“极效＋瞬发”）；天界灵光、斗篷血承＝`spec.SCORE_TODO`。

| 件 | 待实装内容 | 阻塞点 | 计划落点 |
|---|---|---|---|
| 冥界手杖 | V 阶**高等顽强**：①巫妖 28 个道途法术 + 5 条死灵法术常驻、无开关、不吃次数；②非道途法术走开关，每休息 3 次。均不升环 | 需 `MetamagicRodMechanics`（`MaxSpellLevel=10` + `m_AbilitiesWhiteList` 挂 28 个 GUID）+ 自研扣点回调（原生次数逻辑分不清道途/非道途） | `specials.py` 新建 buff；白名单从 `6·巫妖法术白名单` 页快照生成，别手写常量 |
| 桑德罗法杖 | V 阶**高等极效**（同为超魔子系统） | 同缺少 `MetamagicRodMechanics` 的 buff 载体 | `specials.py` |
| 悲歌法杖 | V 阶**名单法术自动延时**（不升环）；否则 V 阶文案落空 | 需要"施法时按法术清单改 `Metamagic` 且不升环"的处理钩子 | `Spellbook.cs` / `specials.py` |
| 雷鸣法杖 | ①V 阶**自由动作转电**（沿用 `StormlordsResolveBuff` 的 `ChangeSpellElementalDamage(Electricity)` 开关）；②电/音波双描述符加成（DC 与每骰加值同时生效） | 转电需要一个 activatable + 每休息次数；双描述符要确认 `AddSpellDiceBonusTrigger` 能挂两个描述符而不双计 | `specials.py` + `PatchFactComponents.cs` |
| 灵魂掠夺法杖 | **按环位回槽**：3 次事件→1 个 8/9/10 环槽，2 次→1 个 5/6/7 环，1 次→1 个 1–4 环；判定先高后低；上限 10 环 1/9 环 2/8 环 3/其余 4；无空槽或达上限则改判"免费施放一次该环法术" | 需要**施法成功钩子** + 每环槽计数 + 免费施放分支（不耗环位、照常占动作、可上超魔） | `SoulreaverRefund.cs`（现有框架，补高环分支） |
| 亚莎八重法杖 | **同发复合超魔**：`MaxSpellLevel=10`、`Metamagic="Empower, Maximize, Intensified"`、每日 4 次、三项共扣一次、不升环 | 需要 clone 原生 MetamagicRod 的 buff（`Items/Rods/MetamagicRodMasterpiece` 是 10 环先例） | `specials.py` |
| 天界法杖 | **友军防护灵光**：30 尺内友军 AC 与豁免 +3 崇圣 | 没有现成"友军灵光"模板（原生多为自身 buff）；需要 `AreaEffectEntity` + 进出范围刷新 | `PatchFactComponents.cs`/`specials.py` |
| 桑德罗斗篷 | **沿亡灵血承范围**（把惑控 DC/法穿的作用域绑到亡灵血承的法术清单） | 血承法术清单要按 `BloodlineArcana`/`BloodlineClassSkill` 关联动态取 | `specials.py` |
| 湮灭法杖 | **道途资源 +3+⌊神话阶/2⌋**（对齐 TTT 写法）；同一时刻只匹配当前道途，换道途/重训/读档由隐藏特性重算 | 八条道途各自的原生池 GUID（`AngelSwordResource`/`DemonRageResource`/`DeadlyMagicResource`/…）；金龙/传奇/虫群无受限池 | `specials.py` + `Registrar` 级隐藏特性 |

> 这 9 项的共同点是：**效果口径已经拍定、文案已经写进游戏**，缺的是机制支点。
> 其中"超魔子系统"一次性解决冥界/桑德罗/悲歌/亚莎四把杖，优先级最高。

### 5.3 设计层未定项（会影响实装口径）

{risks}

### 5.4 逐件标记汇总（来自 `spec.SCORE_TODO`）

{todo_table}
"""


def build_risks_table(risks):
    if not risks:
        return u"（裁决表不可读，跳过。）"
    out = [u"| # | 项 | 说明与建议 | 影响件 |", u"|---|---|---|---|"]
    for r in risks:
        out.append(u"| %s | %s | %s | %s |" % (r["no"], r["item"], r["note"], r["affects"]))
    return u"\n".join(out)


def build_todo_table(items):
    rows = []
    for it in items:
        todo = getattr(spec, "SCORE_TODO", {}).get(it["slug"])
        if todo:
            rows.append(u"| %s | %s |" % (it.get("cn", it["slug"]), todo))
    if not rows:
        return u"（无）"
    return u"\n".join([u"| 件 | 未实装 |", u"|---|---|"] + rows)


FOOTER = u"""
---

## 6. 变更记录（设计层）

| 版本 | 设计改动 |
|---|---|
| 0.1.8 | 15 把法杖 I–III 阶施法收益重排；名单 CL 改用原生 `AddCasterLevelForAbility`；通用元素伤害改每骰 `die`；湮灭"解除检定只算一次"；百宝袋按阶评分封顶 100 |
| 0.1.11b | 15 把法杖补 flavor；天堂法杖改名天界法杖 |
| 0.1.11c | 全部效果文本改原生口吻；23 处法术/附魔中文名按 enGB↔zhCN 反查校正 |
| 0.1.11e | 悲歌/水晶玫瑰补感知·魅力洞察；灵魂掠夺接线回槽 |
| 0.1.11f | 悲歌 IV/V 的"名单 CL"改为学派 CL（惑控/死灵/防护 +1/+2） |
| 0.1.11g | 近战五件收尾（铁羽附魔域、摄魂者首击回血、麒麟换 `ElderIce2d6`、切肉刀倍率+自由动作、完美软剑破绽） |
| 0.1.11h | 17 件近战 I 阶重排（单手给 AC/命中，双手给横扫） |
| 0.1.12o | 近战类型按六代模型重定（天使联盟→Estoc + 附赠擅长；五件→Scimitar） |
| 0.1.12p | I 阶补偿（完美/麒麟 武器伤害 +2、切肉刀 重击倍率 +1）；法杖增强加值各阶固定 +5 |
| 0.1.12r | tooltip 标题去 `+N`（只作用于本 mod 的 37 件） |

---

## 7. 观察项（已实装但需要局内验证）

1. **切肉刀 IV 阶重击倍率**：现按"替换制"= ×3；若游戏内叠加成 ×4，需要把 IV 阶换别的收益。
2. **法杖 I 阶 +5**：1 级拿到 +5 命中是否过强；要削就改 `spec.py` 里 staff 分支的 `_t["enh"] = 5` 一处。
3. **道途共鸣的降级表现**：无对应道途时只保留基础效果，需确认游戏内不显示"无法使用"的空条目。
4. **固定件竞争力**：天界法杖（105,000）与亚莎八重（108,000）同章节同价位，需对比是否有一把被完全压制。
5. **灵魂掠夺回槽**与**完美软剑破绽**：已接线，待局内实测。

---

## 8. 加新件的检查清单

- [ ] `spec.py` 的 `ITEMS` 追加：`slug/cn/en/kind/wtype/donor/shop/cost/stock/tiers`
- [ ] 五阶齐全（或显式 `static`），每阶至少一个新子句，不允许某阶为空
- [ ] 文本走 `tools/gen/text.py` 生成器，不手写整段
- [ ] 法术/附魔名与 enGB↔zhCN 对齐（`Localization/zhCN.json` 反查）
- [ ] 若改 `wtype`：确认 `BASE_DONOR` 有母本，必要时补 `prof`
- [ ] 新组件类型先跑 `tools/build_component_keys.py`
- [ ] 跑完整六步校验链，`validate.py` / `verify_package.py` 都 `RESULT: OK`
- [ ] CHANGELOG 与 ACCEPTANCE 各加一节
"""


def main():
    loc = load_loc()
    items = list(spec.ITEMS)
    rulings, risks, ruling_name = read_rulings()

    pending = [r for r in rulings if any(w in r["status"] for w in (u"待", u"未"))]
    done = [r for r in rulings if r not in pending]

    parts = [HEADER.format(ver=VERSION)]

    # 4.1 总览
    parts.append(u"\n### 4.1 总览\n")
    parts.append(u"| 件 | 类型 | wtype | 价格 | 商人 | 章节 | 阶数 | 待实装 |")
    parts.append(u"|---|---|---|---|---|---|---|---|")
    for it in sorted(items, key=lambda x: (ORDER.index(chapter(x)), x.get("kind") or "",
                                           x.get("cost") or 0)):
        parts.append(u"| %s | %s | `%s` | %s | %s | %s | %s | %s |" % (
            plain(loc.get(it["slug"] + ".name", "")) or it["slug"],
            KIND_CN.get(it.get("kind"), it.get("kind")),
            it.get("wtype") or u"—",
            fmt_gold(it.get("cost")),
            it.get("shop"),
            chapter(it),
            len(it.get("tiers") or []) or u"固定",
            u"⚠️" if pending_of(it) else u""))
    parts.append(u"")

    by_chapter = {}
    for it in items:
        by_chapter.setdefault(chapter(it), []).append(it)
    sec_no = 2
    for ch in ORDER:
        group = by_chapter.get(ch) or []
        if not group:
            continue
        for kind, title in (("staff", u"法杖"), ("melee", u"近战"), ("equipment", u"装备")):
            sub = sorted([x for x in group if x.get("kind") == kind],
                         key=lambda x: x.get("cost") or 0)
            if sub:
                parts.append(section(u"4.%d %s · %s（%d 件）" % (sec_no, ch, title, len(sub)),
                                     sub, loc))
                sec_no += 1

    # 6 待实装
    parts.append(u"\n---\n\n## 5. 已定案但尚未实装\n")
    if ruling_name:
        parts.append(u"> 口径来源：`outputs/%s`（状态列以该表为准）。\n" % ruling_name)
    parts.append(promise_gap())
    if rulings:
        parts.append(u"### 5.1 裁决表当前状态\n")
        parts.append(u"| # | 议题 | 落地口径 | 状态 |")
        parts.append(u"|---|---|---|---|")
        for r in rulings:
            parts.append(u"| %s | %s | %s | %s |" % (r["no"], r["topic"], r["how"], r["status"]))
        parts.append(u"")
    parts.append(PENDING_MANUAL.format(risks=build_risks_table(risks),
                                       todo_table=build_todo_table(items)))

    parts.append(FOOTER)

    text = u"\n".join(parts)
    tmp = OUT + ".tmp"
    with io.open(tmp, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    os.replace(tmp, OUT)
    print("wrote %s (%d chars, %d items, %d rulings, %d risks)"
          % (OUT, len(text), len(items), len(rulings), len(risks)))


if __name__ == "__main__":
    main()
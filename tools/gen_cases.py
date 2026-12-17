#!/usr/bin/env python3
"""生成引擎对照用例：用拾星助手原版引擎算完整输出（含前瞻、锁流派、概率预判、队友、收入折算）。

用例逐候选比对总分（含前瞻）、立即分、前瞻分和全部分项（label + score + short）。
"""
import argparse
import json
import os
import random
import sys


TARGET_TRAITS = ("物理输出", "标记受益", "半血", "效果牌伤害", "多出效果牌", "治疗友方", "星光成长", "经济")


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    ap = argparse.ArgumentParser()
    ap.add_argument("--ref", default=os.path.join(here, "..", "..", "reference", "astral-chip-compass-main"))
    ap.add_argument("--out", default=os.path.join(here, "..", "..", "verify", "cases.json"))
    ap.add_argument("--count", type=int, default=260)
    ap.add_argument("--seed", type=int, default=20261215)
    args = ap.parse_args()

    ref = os.path.abspath(args.ref)
    if ref not in sys.path:
        sys.path.insert(0, ref)
    from advisor.data import load_db  # noqa: E402
    from advisor.pool import State  # noqa: E402
    from advisor.engine import advise  # noqa: E402

    db = load_db()
    if here not in sys.path:
        sys.path.insert(0, here)
    import local_rules  # noqa: E402
    import gen_cases_common as common  # noqa: E402
    from advisor.engine.advice_text import shown_percents  # noqa: E402
    local_rules.inject_local_combos(db)
    rng = random.Random(args.seed)
    heroes = list(db.hero_synergy)
    trait_heroes = [h for h in heroes if set(db.hero_synergy[h].traits) & set(TARGET_TRAITS)]
    choosable = [n for n, c in db.chips.items() if not c.granted and n != "循环往复"]

    # 覆盖新分项的筹码
    feature = [n for n in (
        "美工刀-初级", "美工刀-锋利", "医疗箱-完备治疗", "医疗箱-紧急治疗", "大碗炖肉", "维生素药丸",
        "可口糖果", "缓冲盾牌", "友情徽章", "电流剑", "永动机", "电磁炮", "电击手套", "能量回收",
        "安全气囊", "标靶", "手持风扇-小", "手持风扇-大", "标记喷罐", "普通瞄具", "鹰眼瞄具",
        "魔法箭袋", "忍术飞镖", "银行卡-用不完", "银行卡-余额少", "银行卡-余额多", "ATM机",
        "金色飞星", "紫色飞星", "小猪存钱罐", "汉娜人偶", "星币锤", "手电筒-强光", "探天卫星",
        "魔法秘典", "额外电池", "大铜锣", "三叉戟", "优雅之羽", "小鲤鱼玩偶", "速度轮滑-中级",
        "摩托头盔-高级", "复仇之戟", "诅咒之剑",
    ) if n in db.chips]
    feature_heroes = [h for h in ("邦妮", "凛", "阿尔", "姬梦朝", "姬梦枫", "糖糖", "超天酱",
                                  "梅加斯", "照", "恋", "远野汉娜", "橘雪莉", "潘大猛", "多萝西") if h in heroes]
    teammate_pool = [h for h in ("邦妮", "凛", "阿尔", "姬梦朝", "姬梦枫", "糖糖", "超天酱",
                                 "梅加斯", "照", "恋", "远野汉娜", "橘雪莉", "潘大猛", "多萝西") if h in heroes]
    active_maps = [m for m in db.active_maps()]

    def supported(p):
        return p.label in (
            "角色专属规则", "特性", "其他特性", "大数据", "推荐流派", "锁流派", "组合", "队友",
            "难度", "收入折算", "循环往复", "未收录",
        )

    cases = []
    for i in range(args.count):
        if rng.random() < 0.45:
            hero = rng.choice(feature_heroes) if feature_heroes else rng.choice(heroes)
        elif rng.random() < 0.5 and trait_heroes:
            hero = rng.choice(trait_heroes)
        else:
            hero = rng.choice(heroes)

        # 已有筹码：0~5 个，围绕特性筹码（含治愈来源/美工刀/流派筹码）
        n_owned = rng.choice([0, 0, 1, 1, 2, 2, 3, 3, 4, 5])
        owned = []
        pool = choosable[:]
        rng.shuffle(pool)
        for name in pool:
            if len(owned) >= n_owned:
                break
            if rng.random() < 0.65 or name in feature:
                owned.append(name)
        rnd = rng.choice([None, 1, 2, 3, 4, 5, 6, 8, 10, 12])
        star = rng.choice([0, 0, 1, 1, 2, 2, 3])
        reroll_mode = rng.random()
        if reroll_mode < 0.25:
            rerolls = -1
        else:
            rerolls = rng.choice([0, 0, 1, 2, 3, 4, 5])
        source = rng.choice(["levelup", "levelup", "shop", "task"])
        map_name = rng.choice(active_maps) if (active_maps and rng.random() < 0.25) else None
        normal = rng.random() < 0.15
        diff_name = None
        diff_level = None
        dr = rng.random()
        if dr < 0.12:
            diff_name = rng.choice(["普通", "困难", "噩梦", "疯狂", "极限"])
            normal = diff_name == "普通"
        elif dr < 0.18:
            diff_level = rng.choice(["hard_only", "nightmare_plus", "hard_plus"])
            normal = False

        # 队友：一半没有，一半 1~3 名（真人/电脑混合）
        teammates = []
        if rng.random() < 0.5:
            k = rng.choice([1, 1, 2, 2, 3])
            for _ in range(k):
                th = rng.choice(teammate_pool) if teammate_pool else None
                teammates.append({"hero": th, "bot": rng.random() < 0.35})

        # 候选：保证 3 张不重复
        offer = []
        mode = rng.random()
        if mode < 0.15:
            # 预判组合：治愈来源 + 美工刀 + 另一张
            a = rng.choice([n for n in ("医疗箱-完备治疗", "医疗箱-紧急治疗", "大碗炖肉", "维生素药丸") if n in db.chips])
            b = rng.choice([n for n in ("美工刀-初级", "美工刀-锋利") if n in db.chips])
            offer = [a, b]
        elif mode < 0.30:
            # 开套预判：同流派的配套筹码
            pairs = [("永动机", "电磁炮"), ("永动机", "电流剑"), ("电流剑", "电击手套"),
                     ("金色飞星", "银行卡-用不完"), ("标靶", "鹰眼瞄具"), ("标靶", "普通瞄具")]
            pair = rng.choice(pairs)
            offer = [x for x in pair if x in db.chips]
        elif mode < 0.42:
            # 队友调分 / 刚需：标靶、魔法箭袋、ATM机等 + 真人队友
            offer = rng.sample([n for n in ("标靶", "手持风扇-小", "魔法箭袋", "忍术飞镖", "ATM机", "银行卡-用不完") if n in db.chips], 2)
            if not teammates:
                teammates = [{"hero": rng.choice([h for h in ("邦妮", "凛", "阿尔") if h in heroes]), "bot": rng.random() < 0.3}]
        while len(offer) < 3:
            pool2 = feature if rng.random() < 0.6 else choosable
            cand = rng.choice(pool2)
            if cand not in offer:
                offer.append(cand)
        rng.shuffle(offer)

        st = State(
            hero=hero, star=star, round=rnd, map=map_name, owned=tuple(owned),
            source=source, rerolls=max(0, rerolls), rerolls_known=(rerolls >= 0),
            teammates=tuple(teammates),
            **common.state_difficulty_kwargs(diff_name, normal, diff_level),
        )
        adv = advise(db, st, offer)
        shares = shown_percents(adv)
        exp = []
        for i, e in enumerate(adv.evals):
            parts = [p for p in e.parts if supported(p)]
            exp.append({
                "name": e.chip.name,
                "superseded_by": e.superseded_by,
                "immediate": e.immediate,
                "lookahead": e.lookahead,
                "total": e.total,
                "percent": e.percent,
                "shownPercent": shares.get(i, 0),
                "isTop": adv.best == e.chip.name,
                "parts": [
                    {"label": p.label, "score": p.score, "origin": p.origin,
                     "short": p.short, "reason": p.reason}
                    for p in parts
                ],
            })
        case = {
            "hero": hero,
            "owned": owned,
            "round": rnd,
            "star": star,
            "rerolls": rerolls,
            "source": source,
            "map": map_name,
            "teammates": teammates,
            "offer": offer,
            "expected": exp,
            "expectedReroll": common.expected_reroll(adv),
            "expectedBest": adv.best,
            "expectedTopIndex": adv.top,
            "expectedNotes": common.expected_notes(adv),
        }
        case.update(common.case_difficulty_fields(diff_name, normal, diff_level))
        cases.append(case)

    dst = os.path.abspath(args.out)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    with open(dst, "w", encoding="utf-8", newline="\n") as f:
        json.dump(cases, f, ensure_ascii=False)
    print("wrote", dst, "cases", len(cases))


if __name__ == "__main__":
    main()

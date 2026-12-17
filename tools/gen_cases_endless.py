#!/usr/bin/env python3
"""生成「循环往复」估值的对照用例（完整口径：含前瞻、锁流派、概率预判、队友、收入折算）。"""
import argparse
import json
import os
import random
import sys


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    ap = argparse.ArgumentParser()
    ap.add_argument("--ref", default=os.path.join(here, "..", "..", "reference", "astral-chip-compass-main"))
    ap.add_argument("--out", default=os.path.join(here, "..", "..", "verify", "cases_endless.json"))
    ap.add_argument("--count", type=int, default=80)
    ap.add_argument("--seed", type=int, default=20261216)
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
    choosable = [n for n, c in db.chips.items() if not c.granted]
    others = [n for n in choosable if n != "循环往复"]
    active_maps = [m for m in db.active_maps()]
    feature = [n for n in (
        "美工刀-初级", "美工刀-锋利", "医疗箱-完备治疗", "医疗箱-紧急治疗", "大碗炖肉", "维生素药丸",
        "可口糖果", "缓冲盾牌", "友情徽章", "电流剑", "永动机", "电磁炮", "电击手套", "能量回收",
        "安全气囊", "标靶", "手持风扇-小", "手持风扇-大", "标记喷罐", "普通瞄具", "鹰眼瞄具",
        "银行卡-用不完", "ATM机", "金色飞星", "紫色飞星", "小猪存钱罐", "星币锤", "手电筒-强光",
    ) if n in db.chips]
    teammate_pool = [h for h in ("邦妮", "凛", "阿尔", "姬梦朝", "姬梦枫", "糖糖", "超天酱",
                                 "梅加斯", "照", "恋", "远野汉娜", "橘雪莉", "潘大猛", "多萝西") if h in heroes]

    cases = []
    for i in range(args.count):
        hero = rng.choice(heroes)
        n_owned = rng.choice([0, 0, 1, 2, 3, 4, 5])
        owned = []
        pool = others[:]
        rng.shuffle(pool)
        for name in pool:
            if len(owned) >= n_owned:
                break
            if rng.random() < 0.6 or name in feature:
                owned.append(name)
        rnd = rng.choice([None, 1, 2, 3, 4, 5, 6, 7, 8, 10, 12])
        star = rng.choice([0, 1, 2, 2, 3, 3])
        source = rng.choice(["levelup", "shop", "task"])
        known = rng.random() < 0.75
        rerolls = rng.choice([0, 1, 2, 3, 4, 5]) if known else 0
        map_name = rng.choice(active_maps) if (active_maps and rng.random() < 0.2) else None
        normal = rng.random() < 0.1
        diff_name = None
        diff_level = None
        dr = rng.random()
        if dr < 0.12:
            diff_name = rng.choice(["普通", "困难", "噩梦", "疯狂", "极限"])
            normal = diff_name == "普通"
        elif dr < 0.18:
            diff_level = rng.choice(["hard_only", "nightmare_plus"])
            normal = False
        teammates = []
        if rng.random() < 0.2:
            teammates = [{"hero": rng.choice(teammate_pool), "bot": rng.random() < 0.35}]
        offer = rng.sample(others, 2)
        offer.insert(rng.choice([0, 1, 2]), "循环往复")

        st = State(hero=hero, star=star, round=rnd, map=map_name, owned=tuple(owned),
                   source=source, rerolls=rerolls, rerolls_known=known,
                   teammates=tuple(teammates),
                   **common.state_difficulty_kwargs(diff_name, normal, diff_level))
        adv = advise(db, st, offer)
        shares = shown_percents(adv)
        exp = []
        for i, e in enumerate(adv.evals):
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
                    for p in e.parts
                ],
            })
        case = {
            "hero": hero,
            "owned": owned,
            "round": rnd,
            "star": star,
            "rerolls": rerolls if known else -1,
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

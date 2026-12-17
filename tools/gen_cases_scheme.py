#!/usr/bin/env python3
"""生成自定义筹码方案（schemeJson）对照用例。

分值/分项/前瞻按参考引擎「按方案计算」的完整口径（advisor.advise(..., scheme=Plan(...))）生成；
推荐度、先后、位次按本模组的简化方案口径（同档内标了档位的按顺位、未标记按总分；不做收入降档、档位前瞻对调、
拿不到往后排、同系列接近对调、队友刚需、刷新行）生成，用于验证 C# 的简化实现与声明一致。
"""
import argparse
import json
import os
import sys


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    ap = argparse.ArgumentParser()
    ap.add_argument("--ref", default=os.path.join(here, "..", "..", "reference", "astral-chip-compass-main"))
    ap.add_argument("--out", default=os.path.join(here, "..", "..", "verify", "cases_scheme.json"))
    args = ap.parse_args()

    ref = os.path.abspath(args.ref)
    if ref not in sys.path:
        sys.path.insert(0, ref)
    from advisor.data import load_db  # noqa: E402
    from advisor.pool import State, tie_key  # noqa: E402
    from advisor.engine import advise, Plan  # noqa: E402
    from advisor.engine.advice import softmax  # noqa: E402
    from advisor.engine.advice_text import shown_percents  # noqa: E402
    from advisor.engine.scheme_rank import place_class, place_level, TIER_LEVEL  # noqa: E402

    db = load_db()
    if here not in sys.path:
        sys.path.insert(0, here)
    import local_rules  # noqa: E402
    import gen_cases_common as common  # noqa: E402
    local_rules.inject_local_combos(db)

    TIER_LABEL = {"core": "必选", "first": "推荐", "second": "可选", "avoid": "不选"}

    schemes = [
        {"hero": "邦妮", "name": "标记流", "must": ["标靶"], "recommend": ["普通瞄具", "鹰眼瞄具"],
         "optional": ["手持风扇-大"], "avoid": ["银行卡-余额少"]},
        {"hero": "糖糖", "name": "糖糖经济", "must": ["大碗炖肉"], "recommend": ["银行卡-余额多", "小猪存钱罐"],
         "optional": ["标靶"], "avoid": ["电流剑"]},
        {"hero": "", "name": "通用方案", "must": ["医疗箱-完备治疗"], "recommend": ["标靶", "电流剑"],
         "optional": ["手持风扇-小"], "avoid": ["银行卡-余额少"]},
        {"hero": "凛", "name": "星光流", "must": ["金色飞星"], "recommend": ["紫色飞星", "银行卡-用不完"],
         "optional": ["永动机"], "avoid": ["标靶"]},
    ]

    offers = [
        ["标靶", "普通瞄具", "银行卡-余额少"],
        ["标靶", "手持风扇-大", "电流剑"],
        ["普通瞄具", "医疗箱-完备治疗", "安全气囊"],
        ["大碗炖肉", "银行卡-余额多", "电流剑"],
        ["金色飞星", "紫色飞星", "永动机"],
        ["永动机", "银行卡-余额多", "标靶"],
        ["医疗箱-完备治疗", "手持风扇-小", "优雅之羽"],
        ["银行卡-余额少", "医疗箱-紧急治疗", "普通瞄具"],
    ]
    states = [
        dict(owned=(), star=1, round=4, map=None, source="levelup", normal=False),
        dict(owned=("标靶",), star=2, round=7, map="水乡古镇", source="shop", normal=False),
        dict(owned=(), star=3, round=8, map="魔法学院", source="task", normal=True),
        dict(owned=("电流剑",), star=0, round=2, map=None, source="levelup", normal=False),
    ]

    def scheme_plan(sc):
        tiers = []
        for key, tier in (("must", "core"), ("recommend", "first"), ("optional", "second"), ("avoid", "avoid")):
            for chip in sc.get(key, []):
                if chip in db.chips:
                    tiers.append((chip, tier))
        return Plan(name=sc["name"], hero=sc["hero"], tiers=tuple(tiers))

    def scheme_json(sc):
        return json.dumps(sc, ensure_ascii=False, separators=(",", ":"))

    def simplified_place_payload(evals, places):
        """本模组简化方案的位次/推荐度/先后（与 C# EvaluateScheme 同一口径）。"""
        n = len(evals)
        active = [i for i, e in enumerate(evals) if not e.superseded_by]

        def key(i):
            p = places[i]
            within = p.rank if p.kind == "marked" else -tie_key(evals[i].total)
            return (place_class(p), 0, within, i)
        cands = sorted(active, key=key)
        order = list(cands) + [i for i in range(n) if i not in cands]
        percents = [0.0] * n
        options = [k for k in order if not evals[k].superseded_by]
        if options:
            first = options[0]
            if place_level(places[first]) == TIER_LEVEL["core"]:
                percents[first] = 1.0
            elif not all(place_level(places[k]) == 0 for k in options):
                eligible = [k for k in options if place_level(places[k]) > 0]
                vals = [evals[k].total for k in eligible]
                shares = sorted(softmax(vals, db.rules["softmax"]["temperature"]), reverse=True)
                for k, p in zip(eligible, shares):
                    percents[k] = p
        # 显示的整数百分数（最大余数法，行=非替代候选的原始顺序，无刷新）
        rows = [i for i in range(n) if not evals[i].superseded_by]
        unit = 10 ** 7
        units = [round(tie_key(percents[i]) * 10 ** 9) for i in rows]
        shown = [u // unit for u in units]
        order_idx = sorted(range(len(rows)), key=lambda k: -units[k])
        rank = {k: r for r, k in enumerate(order_idx)}
        target = round(sum(units) / unit)
        missing = max(0, min(len(rows), target - sum(shown)))
        for k in sorted(range(len(rows)), key=lambda k: (-(units[k] % unit), rank[k]))[:missing]:
            shown[k] += 1
        shown_map = {rows[k]: shown[k] for k in range(len(rows))}
        tier_map = {}
        for i in range(n):
            p = places[i]
            if p.kind == "marked":
                tier_map[i] = (p.tier, f"{TIER_LABEL[p.tier]} {p.rank}", p.rank or 0)
            elif p.kind == "locked":
                tier_map[i] = ("locked", "其他流派", 0)
            else:
                tier_map[i] = (p.kind, "未标记", 0)
        return order, percents, shown_map, tier_map

    cases = []
    stats = {"scheme_cases": 0, "active": 0}
    for sc in schemes:
        plan = scheme_plan(sc)
        for offer in offers:
            if any(c not in db.chips for c in offer):
                continue
            for stc in states:
                kw = dict(hero=sc["hero"] or "邦妮", star=stc["star"], round=stc["round"], map=stc["map"],
                          owned=tuple(stc["owned"]), source=stc["source"], rerolls=0, rerolls_known=False,
                          difficulty="normal" if stc["normal"] else None)
                st = State(**kw)
                adv = advise(db, st, offer, scheme=plan)
                evals = adv.evals
                places = adv.ranking.places
                order, percents, shown_map, tier_map = simplified_place_payload(evals, places)
                exp = []
                for i, e in enumerate(evals):
                    tier, label, rank = tier_map[i]
                    exp.append({
                        "name": e.chip.name,
                        "superseded_by": e.superseded_by,
                        "immediate": e.immediate,
                        "lookahead": e.lookahead,
                        "total": e.total,
                        "percent": percents[i],
                        "shownPercent": shown_map.get(i, 0),
                        "isTop": i == order[0],
                        "schemeTier": tier,
                        "tierLabel": label,
                        "tierRank": rank,
                        "parts": [
                            {"label": p.label, "score": p.score, "origin": p.origin,
                             "short": p.short, "reason": p.reason}
                            for p in e.parts
                        ],
                    })
                case = {
                    "hero": sc["hero"] or "邦妮",
                    "owned": list(stc["owned"]),
                    "round": stc["round"],
                    "star": stc["star"],
                    "rerolls": -1,
                    "source": stc["source"],
                    "map": stc["map"],
                    "teammates": [],
                    "offer": list(offer),
                    "schemeJson": scheme_json(sc),
                    "expected": exp,
                    "expectedReroll": None,
                    "expectedBest": evals[order[0]].chip.name,
                    "expectedTopIndex": order[0],
                    "expectedOrder": order,
                    "expectedSchemeActive": True,
                    "expectedSchemeName": sc["name"],
                    "expectedNotes": common.expected_notes(adv),
                }
                case.update(common.case_difficulty_fields(None, stc["normal"], None))
                cases.append(case)
                stats["scheme_cases"] += 1

    # 角色不匹配（方案不生效）：按默认推荐计算
    inactive = [
        (schemes[3], "邦妮", ["标靶", "普通瞄具", "银行卡-余额少"], dict(owned=(), star=1, round=4, map=None, source="levelup", normal=False)),
        (schemes[0], "糖糖", ["大碗炖肉", "银行卡-余额多", "标靶"], dict(owned=(), star=2, round=6, map=None, source="shop", normal=False)),
    ]
    for sc, hero, offer, stc in inactive:
        kw = dict(hero=hero, star=stc["star"], round=stc["round"], map=stc["map"],
                  owned=tuple(stc["owned"]), source=stc["source"], rerolls=0, rerolls_known=False,
                  difficulty="normal" if stc["normal"] else None)
        st = State(**kw)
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
                "schemeTier": "",
                "tierLabel": "",
                "tierRank": 0,
                "parts": [
                    {"label": p.label, "score": p.score, "origin": p.origin,
                     "short": p.short, "reason": p.reason}
                    for p in e.parts
                ],
            })
        case = {
            "hero": hero,
            "owned": list(stc["owned"]),
            "round": stc["round"],
            "star": stc["star"],
            "rerolls": -1,
            "source": stc["source"],
            "map": stc["map"],
            "teammates": [],
            "offer": list(offer),
            "schemeJson": scheme_json(sc),
            "expected": exp,
            "expectedReroll": None,
            "expectedBest": adv.best,
            "expectedTopIndex": adv.top,
            "expectedOrder": [],
            "expectedSchemeActive": False,
            "expectedSchemeName": "",
            "expectedNotes": common.expected_notes(adv),
        }
        case.update(common.case_difficulty_fields(None, stc["normal"], None))
        cases.append(case)

    dst = os.path.abspath(args.out)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    with open(dst, "w", encoding="utf-8", newline="\n") as f:
        json.dump(cases, f, ensure_ascii=False)
    print("wrote", dst, "cases", len(cases), stats)


if __name__ == "__main__":
    main()

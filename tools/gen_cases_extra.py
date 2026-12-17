#!/usr/bin/env python3
"""补充定向用例：繁体地图名别名（mapAliases）、按难度取地图进度上限/任务数、方案模式下不产出刷新行。"""
import argparse
import json
import os
import sys


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    ap = argparse.ArgumentParser()
    ap.add_argument("--ref", default=os.path.join(here, "..", "..", "reference", "astral-chip-compass-main"))
    ap.add_argument("--out", default=os.path.join(here, "..", "..", "verify", "cases_extra.json"))
    args = ap.parse_args()

    ref = os.path.abspath(args.ref)
    if ref not in sys.path:
        sys.path.insert(0, ref)
    from advisor.data import load_db  # noqa: E402
    from advisor.pool import State, tie_key  # noqa: E402
    from advisor.engine import advise, Plan  # noqa: E402
    from advisor.engine.advice_text import shown_percents  # noqa: E402

    db = load_db()
    if here not in sys.path:
        sys.path.insert(0, here)
    import local_rules  # noqa: E402
    import gen_cases_common as common  # noqa: E402
    local_rules.inject_local_combos(db)

    cases = []
    # 繁体地图名：ModEntry 直接把游戏本地化的地图名传给 Evaluate，引擎用 mapAliases 归一
    for m in ("水乡古镇", "魔法学院", "星趴·梦想号", "御魂庆典", "龙宫游乐园"):
        info = db.map_info.get(m)
        if info is None or not info.hant:
            continue
        hant = info.hant
        for dn in ("普通", "困难", "噩梦", "疯狂", "极限"):
            kw = common.state_difficulty_kwargs(dn)
            for hero, offer, rnd, star, rerolls in (
                ("糖糖", ["银行卡-余额多", "金色飞星", "小猪存钱罐"], 5, 2, 2),
                ("南希露", ["摩托头盔-高级", "复仇之戟", "安全气囊"], 8, 3, 1),
            ):
                st = State(hero=hero, star=star, round=rnd, map=m, owned=(), source="task",
                           rerolls=rerolls, rerolls_known=True, **kw)
                adv = advise(db, st, offer)
                shares = shown_percents(adv)
                exp = []
                for i, e in enumerate(adv.evals):
                    exp.append({
                        "name": e.chip.name, "superseded_by": e.superseded_by,
                        "immediate": e.immediate, "lookahead": e.lookahead, "total": e.total,
                        "percent": e.percent, "shownPercent": shares.get(i, 0),
                        "isTop": adv.best == e.chip.name,
                        "parts": [{"label": p.label, "score": p.score, "origin": p.origin,
                                   "short": p.short, "reason": p.reason} for p in e.parts],
                    })
                case = {
                    "hero": hero, "owned": [], "round": rnd, "star": star, "rerolls": rerolls,
                    "source": "task", "map": hant, "teammates": [], "offer": offer,
                    "expected": exp,
                    "expectedReroll": common.expected_reroll(adv),
                    "expectedBest": adv.best, "expectedTopIndex": adv.top,
                    "expectedNotes": common.expected_notes(adv),
                }
                case.update(common.case_difficulty_fields(dn, False, None))
                cases.append(case)
        # 知道档位、不知道难度名 + 繁体地图名
        for lv in ("hard_only", "nightmare_plus"):
            kw = common.state_difficulty_kwargs(None, False, lv)
            st = State(hero="凛", star=2, round=6, map=m, owned=("标靶",), source="shop",
                       rerolls=3, rerolls_known=True, **kw)
            offer = ["摩托头盔-高级", "安全气囊", "银行卡-余额多"]
            adv = advise(db, st, offer)
            shares = shown_percents(adv)
            exp = []
            for i, e in enumerate(adv.evals):
                exp.append({
                    "name": e.chip.name, "superseded_by": e.superseded_by,
                    "immediate": e.immediate, "lookahead": e.lookahead, "total": e.total,
                    "percent": e.percent, "shownPercent": shares.get(i, 0),
                    "isTop": adv.best == e.chip.name,
                    "parts": [{"label": p.label, "score": p.score, "origin": p.origin,
                               "short": p.short, "reason": p.reason} for p in e.parts],
                })
            case = {
                "hero": "凛", "owned": ["标靶"], "round": 6, "star": 2, "rerolls": 3,
                "source": "shop", "map": hant, "teammates": [], "offer": offer,
                "expected": exp,
                "expectedReroll": common.expected_reroll(adv),
                "expectedBest": adv.best, "expectedTopIndex": adv.top,
                "expectedNotes": common.expected_notes(adv),
            }
            case.update(common.case_difficulty_fields(None, False, lv))
            cases.append(case)

    # 方案模式 + 有刷新次数：简化版方案不产出刷新行（expectedReroll=null）
    sc = {"hero": "邦妮", "name": "标记流", "must": ["标靶"], "recommend": ["普通瞄具", "鹰眼瞄具"],
          "optional": ["手持风扇-大"], "avoid": ["银行卡-余额少"]}
    plan = Plan(name=sc["name"], hero=sc["hero"],
                tiers=(("标靶", "core"), ("普通瞄具", "first"), ("鹰眼瞄具", "first"),
                       ("手持风扇-大", "second"), ("银行卡-余额少", "avoid")))
    for offer in (["标靶", "普通瞄具", "银行卡-余额少"], ["手持风扇-大", "电流剑", "银行卡-余额多"]):
        st = State(hero="邦妮", star=1, round=4, owned=(), source="levelup", rerolls=3, rerolls_known=True)
        adv = advise(db, st, offer, scheme=plan)
        exp = []
        for e in adv.evals:
            exp.append({
                "name": e.chip.name, "superseded_by": e.superseded_by,
                "immediate": e.immediate, "lookahead": e.lookahead, "total": e.total,
                "parts": [{"label": p.label, "score": p.score, "origin": p.origin,
                           "short": p.short, "reason": p.reason} for p in e.parts],
            })
        cases.append({
            "hero": "邦妮", "owned": [], "round": 4, "star": 1, "rerolls": 3,
            "source": "levelup", "map": None, "teammates": [], "offer": offer,
            "schemeJson": json.dumps(sc, ensure_ascii=False, separators=(",", ":")),
            "expected": exp,
            "expectedReroll": None,
            "expectedSchemeActive": True,
            "expectedSchemeName": sc["name"],
            "expectedNotes": common.expected_notes(adv),
            "isNormalDifficulty": False,
        })

    dst = os.path.abspath(args.out)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    with open(dst, "w", encoding="utf-8", newline="\n") as f:
        json.dump(cases, f, ensure_ascii=False)
    print("wrote", dst, "cases", len(cases))


if __name__ == "__main__":
    main()

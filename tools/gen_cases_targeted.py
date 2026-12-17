#!/usr/bin/env python3
"""生成定向覆盖用例：逐步覆盖锁流派、收入折算、概率预判（开套/治愈/美工刀）、队友与刚需、前瞻等分项。"""
import argparse
import json
import os
import sys


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    ap = argparse.ArgumentParser()
    ap.add_argument("--ref", default=os.path.join(here, "..", "..", "reference", "astral-chip-compass-main"))
    ap.add_argument("--out", default=os.path.join(here, "..", "..", "verify", "cases_targeted.json"))
    ap.add_argument("--out-local", default=os.path.join(here, "..", "..", "verify", "cases_local.json"))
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
    scenarios = []

    def add(hero, owned, offer, round=None, star=0, rerolls=None, source="levelup", map_name=None,
            normal=False, teammates=(), diff_name=None, diff_level=None, group=None):
        for n in owned:
            if n not in db.chips:
                return
        for n in offer:
            if n not in db.chips:
                return
        for t in teammates:
            if t["hero"] is not None and t["hero"] not in db.heroes:
                return
        scenarios.append(dict(hero=hero, owned=list(owned), offer=list(offer), round=round, star=star,
                              rerolls=rerolls, source=source, map=map_name, normal=normal,
                              teammates=[dict(t) for t in teammates],
                              difficulty_name=diff_name, difficulty_level_only=diff_level, group=group))

    phys = ["美咲", "Z3000", "邦妮", "阿兰娜", "糖糖", "姬梦枫", "南希露", "多萝西"]

    # ---- 队友与刚需（[[need]]）
    for hero in ("梅加斯", "邦妮", "凛"):
        for mate in ("邦妮", "凛", "阿尔"):
            for bot in (False, True):
                add(hero, ["医疗箱-完备治疗"], ["魔法箭袋", "忍术飞镖", "标靶"], round=3, star=1,
                    teammates=[{"hero": mate, "bot": bot}])
                add(hero, [], ["标靶", "手持风扇-小", "ATM机"], round=2, star=1,
                    teammates=[{"hero": mate, "bot": bot}])

    # ---- 队友调分（含真人/电脑/待识别）
    mate_scenarios = [
        ("邦妮", ["标靶", "普通瞄具", "医疗箱-紧急治疗"], [{"hero": "凛", "bot": False}]),
        ("邦妮", ["标靶", "普通瞄具", "医疗箱-紧急治疗"], [{"hero": "凛", "bot": True}]),
        ("糖糖", ["大碗炖肉", "友情徽章", "标靶"], [{"hero": "凛", "bot": False}, {"hero": "邦妮", "bot": False}]),
        ("糖糖", ["大碗炖肉", "友情徽章", "标靶"], [{"hero": "凛", "bot": True}, {"hero": "邦妮", "bot": True}]),
        ("照", ["额外电池", "优雅之羽", "标靶"], [{"hero": "邦妮", "bot": False}, {"hero": "凛", "bot": False}, {"hero": "阿尔", "bot": False}]),
        ("超天酱", ["额外电池", "梦想号模型", "糖果会员证"], [{"hero": "糖糖", "bot": False}]),
        ("糖糖", ["摩托头盔-高级", "摩托头盔-中级", "额外电池"], [{"hero": "超天酱", "bot": False}]),
        ("姬梦枫", ["额外电池", "魔法秘典", "小猪存钱罐"], [{"hero": "姬梦朝", "bot": False}]),
        ("姬梦朝", ["魔法秘典", "小猪存钱罐", "友情徽章"], [{"hero": "姬梦枫", "bot": False}]),
        ("远野汉娜", ["速度轮滑-中级", "永动机", "梦想号模型"], [{"hero": "橘雪莉", "bot": False}]),
        ("摩西", ["小鲤鱼玩偶", "标靶", "普通瞄具"], [{"hero": "恋", "bot": False}]),
        ("潘大猛", ["友情徽章", "大碗炖肉", "标靶"], [{"hero": "凛", "bot": True}, {"hero": "邦妮", "bot": True}]),
        ("美咲", ["医疗箱-完备治疗", "医疗箱-紧急治疗", "大碗炖肉"], [{"hero": "姬梦朝", "bot": False}]),
        ("美咲", ["医疗箱-完备治疗", "医疗箱-紧急治疗", "大碗炖肉"], [{"hero": "姬梦朝", "bot": True}]),
        ("邦妮", ["标靶", "手持风扇-小", "银行卡-用不完"], [{"hero": None, "bot": False}]),
        ("邦妮", ["标靶", "手持风扇-小", "银行卡-用不完"], [{"hero": "凛", "bot": False}, {"hero": None, "bot": True}]),
    ]
    for hero, offer, mates in mate_scenarios:
        add(hero, [], offer, round=3, star=1, teammates=mates)

    # ---- 美工刀 / 治愈来源（提前加分、折算、美工刀预判）
    for hero in phys:
        for owned in ([], ["医疗箱-紧急治疗"], ["美工刀-初级"], ["医疗箱-完备治疗", "美工刀-初级"]):
            for offer in (["医疗箱-完备治疗", "美工刀-初级", "标靶"],
                          ["医疗箱-紧急治疗", "美工刀-锋利", "电流剑"],
                          ["大碗炖肉", "美工刀-初级", "普通瞄具"]):
                add(hero, owned, offer, round=4, star=1, source="levelup")
                add(hero, owned, offer, round=4, star=3, source="shop")
    # 队友带治疗友方特性视同已有治愈来源
    for hero in ("美咲", "邦妮", "Z3000"):
        add(hero, [], ["美工刀-初级", "医疗箱-完备治疗", "标靶"], round=5, star=2,
            teammates=[{"hero": "姬梦朝", "bot": False}])
        add(hero, [], ["美工刀-初级", "医疗箱-完备治疗", "标靶"], round=5, star=2,
            teammates=[{"hero": "多萝西", "bot": True}])

    # ---- 开套预判（充能 / 标记 / 星光）
    for hero in ("凛", "邦妮", "阿尔", "糖糖"):
        for owned in ([], ["永动机"], ["标靶"], ["金色飞星"]):
            for offer in (["永动机", "电磁炮", "电流剑"],
                          ["标靶", "鹰眼瞄具", "手持风扇-大"],
                          ["金色飞星", "银行卡-用不完", "紫色飞星"],
                          ["安全气囊", "永动机", "电流剑"]):
                add(hero, owned, offer, round=3, star=1)
                add(hero, owned, offer, round=6, star=2, rerolls=2, source="task")

    # ---- 锁流派（1 个已有流派，候选占满第 2 个流派，推荐流派仍在）
    lock_candidates = [
        ("凛", ["标靶"]), ("邦妮", ["标靶"]), ("阿尔", ["金色飞星"]),
        ("美咲", ["电流剑"]), ("糖糖", ["大碗炖肉"]),
    ]
    for hero, owned in lock_candidates:
        offers = [["电流剑", "医疗箱-完备治疗", "标靶"],
                  ["永动机", "医疗箱-紧急治疗", "普通瞄具"],
                  ["美工刀-初级", "金色飞星", "大碗炖肉"],
                  ["银行卡-用不完", "标靶", "电流剑"]]
        for offer in offers:
            for star in (0, 2, 3):
                for rnd in (None, 5):
                    add(hero, owned, offer, round=rnd, star=star, rerolls=1)
        # 两个已有流派时不应再加锁流派
        add(hero, owned + (["电流剑"] if "电流剑" not in owned else ["标靶"]), ["永动机", "医疗箱-完备治疗", "普通瞄具"], round=3, star=1)

    # ---- 收入折算（星光 / 星币 / 金色飞星 / 银行晚拿 / 3 星 / 普通难度 / 经济角色）
    income_chips = ["银行卡-余额少", "银行卡-余额多", "银行卡-用不完", "金色飞星", "紫色飞星",
                    "小猪存钱罐", "汉娜人偶", "星币锤", "缓冲盾牌", "手电筒-强光", "ATM机", "“8面”骰子"]
    income_chips = [c for c in income_chips if c in db.chips]
    for i in range(0, len(income_chips) - 2, 3):
        offer = income_chips[i:i + 3]
        if len(offer) < 3:
            continue
        for hero in ("阿尔", "潘大猛", "糖糖"):
            for rnd in (None, 1, 4, 8):
                for star in (0, 3):
                    add(hero, [], offer, round=rnd, star=star, source="levelup")
            add(hero, ["金色飞星"], offer, round=7, star=3, normal=True)

    # ---- 难度 / 地图 / 前缀未收录 / 不同刷新与来源
    for hero in ("凛", "邦妮", "糖糖", "美咲"):
        offer = ["摩托头盔-高级", "医疗箱-完备治疗", "安全气囊"]
        for normal in (False, True):
            for map_name in (None, "水乡古镇"):
                add(hero, [], offer, round=4, star=1, normal=normal, map_name=map_name)
        add(hero, ["循环往复"], ["标靶", "普通瞄具", "电流剑"], round=4, star=2, rerolls=3, source="shop")
        add(hero, [], ["标靶", "普通瞄具", "电流剑"], round=8, star=3, rerolls=-1, source="task")

    # ---- 本地补充：半血与回血/治愈类冲突（希罗 / Z3000 / 帕帕拉 / 照）
    for hero in ("二阶堂希罗", "Z3000", "帕帕拉", "照"):
        for half in ("肾上腺素-高效", "磨刀石"):
            for heal in ("缓冲盾牌", "大碗炖肉", "医疗箱-完备治疗", "医疗箱-紧急治疗", "可口糖果", "维生素药丸", "友情徽章"):
                add(hero, [half], [heal, "手持风扇-大", "优雅之羽"], round=9, star=3, group="local")
                add(hero, [heal], [half, "手持风扇-大", "优雅之羽"], round=9, star=3, group="local")

    # ---- 刷新行（reroll）：三张低分 + 不同刷新次数 / 星数 / 轮次 / 来源 / 未知次数
    for hero in ("派德曼", "凛"):
        for offer in (["会员推荐信", "小猪存钱罐", "书签"], ["星币锤", "美工刀-初级", "大碗炖肉"]):
            for si, star in enumerate((0, 2, 3)):
                for ri, rerolls in enumerate((1, 2, 4)):
                    for rnd in (4, 9):
                        src = ("levelup", "shop", "task")[(si + ri) % 3]
                        add(hero, [], offer, round=rnd, star=star, rerolls=rerolls, source=src)
            add(hero, [], offer, round=5, star=1, rerolls=-1)
    # 刷新与队友刚需同时出现
    for hero in ("梅加斯", "邦妮", "凛"):
        for mate in ("邦妮", "凛"):
            for rerolls in (1, 3):
                add(hero, [], ["标靶", "魔法箭袋", "忍术飞镖"], round=3, star=1, rerolls=rerolls,
                    teammates=[{"hero": mate, "bot": False}])
                add(hero, [], ["标靶", "手持风扇-小", "ATM机"], round=2, star=1, rerolls=rerolls,
                    teammates=[{"hero": mate, "bot": False}])

    # ---- 难度：普通 / 困难 / 噩梦 / 疯狂 / 极限（极端与噩梦分项、地图进度上限与任务等级按难度）
    diff_names = ("普通", "困难", "噩梦", "疯狂", "极限")
    diff_offers = (
        ["摩托头盔-高级", "复仇之戟", "诅咒之剑"],
        ["摩托头盔-中级", "安全气囊", "三叉戟"],
        ["重生人偶", "医疗箱-完备治疗", "时间怀表"],
    )
    diff_combos = (
        (4, 1, None, "levelup"),
        (8, 2, "水乡古镇", "shop"),
        (6, 3, "星趴·梦想号", "task"),
        (9, 1, "魔法学院", "task"),
    )
    for dn in diff_names:
        for hero in ("南希露", "凛", "糖糖"):
            for oi, offer in enumerate(diff_offers):
                rnd, star, map_name, source = diff_combos[(diff_names.index(dn) + oi) % len(diff_combos)]
                add(hero, [], offer, round=rnd, star=star, rerolls=2, source=source,
                    map_name=map_name, diff_name=dn)
        for offer in (["摩托头盔-高级", "安全气囊", "医疗箱-完备治疗"],
                      ["银行卡-余额多", "金色飞星", "小猪存钱罐"]):
            for map_name in ("水乡古镇", "魔法学院", "星趴·梦想号", "御魂庆典"):
                add("糖糖" if offer[0] == "银行卡-余额多" else "南希露", [], offer, round=5, star=2,
                    rerolls=1, source="task", map_name=map_name, diff_name=dn)
    # 只知道难度档位（difficultyLevel）、不知道具体难度名
    for lv in ("hard_only", "nightmare_plus", "hard_plus"):
        for hero in ("南希露", "凛"):
            for offer in (["摩托头盔-高级", "安全气囊", "医疗箱-完备治疗"], ["银行卡-余额多", "紫色飞星", "标靶"]):
                for map_name in ("星趴·梦想号", "水乡古镇"):
                    add(hero, [], offer, round=6, star=2, rerolls=2, source="task",
                        map_name=map_name, diff_level=lv)

    # 未收录候选（按稀有度给中性分）
    for hero in ("凛", "邦妮"):
        add(hero, ["标靶"], ["未收录测试筹码", "普通瞄具", "电流剑"], round=3, star=1)

    cases = []
    local_cases = []
    stats = {"school_build": 0, "heal_advance": 0, "heal_discount": 0, "knife": 0,
             "need": 0, "teammates": 0, "lock": 0, "income": 0, "lookahead": 0, "endless": 0,
             "reroll": 0, "extreme": 0, "nightmare": 0}
    for sc in scenarios:
        st = State(
            hero=sc["hero"], star=sc["star"], round=sc["round"], map=sc["map"],
            owned=tuple(sc["owned"]), source=sc["source"],
            rerolls=max(0, sc["rerolls"]) if sc["rerolls"] is not None else 0,
            rerolls_known=(sc["rerolls"] is not None and sc["rerolls"] >= 0),
            teammates=tuple((t["hero"], t["bot"]) for t in sc["teammates"]),
            **common.state_difficulty_kwargs(sc["difficulty_name"], sc["normal"], sc["difficulty_level_only"]),
        )
        adv = advise(db, st, sc["offer"])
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
            if abs(e.lookahead) > 1e-9:
                stats["lookahead"] += 1
            for p in e.parts:
                if p.origin == "school_build":
                    stats["school_build"] += 1
                if p.origin == "heal_advance":
                    stats["heal_advance"] += 1
                if p.origin == "heal_discount":
                    stats["heal_discount"] += 1
                if p.label == "组合" and (p.short or "").startswith("之后获得美工刀"):
                    stats["knife"] += 1
                if p.origin == "need":
                    stats["need"] += 1
                if p.label == "队友":
                    stats["teammates"] += 1
                if p.label == "锁流派":
                    stats["lock"] += 1
                if p.label == "收入折算":
                    stats["income"] += 1
                if p.label == "循环往复":
                    stats["endless"] += 1
                if p.origin == "extreme":
                    stats["extreme"] += 1
                if p.origin == "survival_nightmare":
                    stats["nightmare"] += 1
        if adv.reroll is not None:
            stats["reroll"] += 1
        case = {
            "hero": sc["hero"],
            "owned": sc["owned"],
            "round": sc["round"],
            "star": sc["star"],
            "rerolls": sc["rerolls"] if sc["rerolls"] is not None else -1,
            "source": sc["source"],
            "map": sc["map"],
            "teammates": sc["teammates"],
            "offer": sc["offer"],
            "expected": exp,
            "expectedReroll": common.expected_reroll(adv),
            "expectedBest": adv.best,
            "expectedTopIndex": adv.top,
            "expectedNotes": common.expected_notes(adv),
        }
        case.update(common.case_difficulty_fields(sc["difficulty_name"], sc["normal"], sc["difficulty_level_only"]))
        cases.append(case)
        if sc.get("group") == "local":
            local_cases.append(case)

    dst = os.path.abspath(args.out)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    with open(dst, "w", encoding="utf-8", newline="\n") as f:
        json.dump(cases, f, ensure_ascii=False)
    dst_local = os.path.abspath(args.out_local)
    os.makedirs(os.path.dirname(dst_local), exist_ok=True)
    with open(dst_local, "w", encoding="utf-8", newline="\n") as f:
        json.dump(local_cases, f, ensure_ascii=False)
    print("wrote", dst, "cases", len(cases), stats, "| local", len(local_cases), "->", dst_local)


if __name__ == "__main__":
    main()

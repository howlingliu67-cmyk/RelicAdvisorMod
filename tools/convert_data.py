#!/usr/bin/env python3
"""把拾星助手（astral-chip-compass）的数据与规则库转成模组用的 JSON。

用法（在仓库任意目录执行均可）：
    python3 tools/convert_data.py

默认从 ../../reference/astral-chip-compass-main 读取（工作区里已放好的参考仓库），
输出到 ../data/advisor_data.json。拾星助手更新数据后重新运行本脚本即可。

数据来源许可：拾星助手的 data/ 与 mechanics/ 采用 CC BY-SA 4.0（改编自 Astral Party Wiki），
本脚本只做格式转换与字段重命名，不改变规则含义。
"""
import argparse
import json
import os
import sys


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    ap = argparse.ArgumentParser()
    ap.add_argument("--ref", default=os.path.join(here, "..", "..", "reference", "astral-chip-compass-main"))
    ap.add_argument("--out", default=os.path.join(here, "..", "data", "advisor_data.json"))
    ap.add_argument("--local-conflicts", default=os.path.join(here, "local_conflicts.json"))
    ap.add_argument("--no-local", action="store_true", help="不合并本地补充冲突规则（用于和上游数据做纯对照）")
    args = ap.parse_args()

    if here not in sys.path:
        sys.path.insert(0, here)
    import local_rules  # noqa: E402

    ref = os.path.abspath(args.ref)
    if ref not in sys.path:
        sys.path.insert(0, ref)
    from advisor.data import load_db  # noqa: E402

    db = load_db()

    def rule_dict(r):
        return {
            "chips": sorted(r.chips),
            "score": r.score,
            "reason": r.reason,
            "short": r.short,
            "origin": r.origin,
            "maps": sorted(r.maps),
            "needsOwned": sorted(r.needs_owned),
            "maxRound": r.max_round,
            "minRound": r.min_round,
            "difficulty": r.difficulty,
            "needsSource": r.needs_source,
            "withoutSource": r.without_source,
            "heroGroups": sorted(r.hero_groups),
            "ownSchool": r.own_school,
            "net": dict(r.net) if r.net else {},
        }

    chips = {}
    chip_aliases = {}
    for name, c in db.chips.items():
        chips[name] = {
            "rarity": c.rarity,
            "base": c.base,
            "growthRound": c.growth_round,
            "school": c.school,
            "tags": list(c.tags),
            "classPoints": dict(c.class_points),
            "fit": sorted(c.fit),
            "fitMinor": sorted(c.fit_minor),
            "maps": list(c.maps),
            "group": c.group,
            "effect": c.effect,
            "granted": c.granted,
            "pools": list(c.pools),
        }
        for alias in (c.hant, *c.aliases):
            if alias and alias != name:
                chip_aliases[alias] = name

    heroes = {}
    hero_aliases = {}
    for name, h in db.heroes.items():
        names = []
        for a in (h.name, *h.aliases, h.hant, h.hant_title, h.hant_full_name, h.title, h.full_name):
            if a and a not in names:
                names.append(a)
        heroes[name] = {
            "id": h.id,
            "group": h.group,
            "weights": dict(h.weights),
            "displayName": h.label,
            "aliases": names,
        }
        for a in names:
            if a != name and a not in hero_aliases:
                hero_aliases[a] = name

    hero_synergy = {}
    for name, hs in db.hero_synergy.items():
        keep = hs.keep_schools
        hero_synergy[name] = {
            "traits": list(hs.traits),
            "schools": list(hs.schools),
            "why": hs.why,
            "keepSchools": keep if isinstance(keep, bool) else list(keep),
            "keepSchoolsPenalty": hs.keep_schools_penalty,
            "schoolSkip": list(hs.school_skip),
            "rules": [rule_dict(r) for r in hs.rules],
            "bigdataRules": [rule_dict(r) for r in hs.bigdata_rules],
        }

    combos = []
    for c in db.combos:
        combos.append({
            "name": c.name,
            "owned": sorted(c.owned),
            "chips": sorted(c.chips),
            "score": c.score,
            "reason": c.reason,
            "heroes": sorted(c.heroes),
            "traits": sorted(c.traits),
            "exclude": sorted(c.exclude),
            "excludeTraits": sorted(c.exclude_traits),
        })

    series = []
    for p in db.series:
        series.append({
            "low": p.low,
            "high": p.high,
            "strict": bool(p.strict),
            "lowGain": p.low_gain,
            "highGain": p.high_gain,
            "tip": p.tip,
        })

    r = db.rules
    surv = r.get("survival") or {}
    survival_values = {}
    for rule in db.trait_rules.get(surv.get("trait", ""), ()):
        if rule.score > 0:
            for chip in rule.chips:
                if rule.score > survival_values.get(chip, 0.0):
                    survival_values[chip] = rule.score

    syn = r["synergy"]
    off = r["official"]
    hk = r.get("heal_knife") or {}
    sb = r.get("school_build") or {}
    inc = r["income"]
    la = r["lookahead"]
    rules = {
        "synergy": {
            "school": syn["school"],
            "keepSchools": syn.get("keep_schools"),
            "lockSchool": syn.get("lock_school", 0),
            "core": syn.get("core", 110),
            "coreLead": syn.get("core_lead", 30),
            "extraRuleFactor": syn["extra_rule_factor"],
            "cap": syn["cap"],
        },
        "pool": {
            "maxSchools": r["pool"]["max_schools"],
        },
        "official": {
            "classThreshold": off["class_threshold"],
            "growth": off["growth"],
            "fit": off["fit"],
            "fitMinor": off["fit_minor"],
            "tag": off["tag"],
            "keyword": off["keyword"],
            "keywordSchools": list(off["keyword_schools"]),
            "recommend": off["recommend"],
            "strong": off["strong"],
        },
        "survival": {
            "trait": surv.get("trait", ""),
            "factor": surv.get("factor", 0.0),
            "fighterTraits": list(surv.get("fighter_traits", ())),
            "fighterChips": list(surv.get("fighter_chips", ())),
            "fighterFactor": surv.get("fighter_factor", 0.0),
            "nightmareChips": list(surv.get("nightmare_chips", ())),
            "nightmareFactor": surv.get("nightmare_factor", 0.0),
            "nightmareTraitFactor": surv.get("nightmare_trait_factor", 0.0),
            "skipMaps": {k: list(v) for k, v in (surv.get("skip_maps") or {}).items()},
            "values": survival_values,
        },
        "extreme": {
            "difficulty": (r.get("extreme") or {}).get("difficulty", "极限"),
            "chips": dict((r.get("extreme") or {}).get("chips") or {}),
            "reasons": dict((r.get("extreme") or {}).get("reasons") or {}),
        },
        "softmax": {
            "temperature": r["softmax"]["temperature"],
        },
        "advice": {
            "recommendTotal": r["advice"]["recommend_total"],
            "seriesNear": r["advice"]["series_near"],
        },
        "healKnife": {
            "traits": list(hk.get("traits", ())),
            "knives": list(hk.get("knives", ())),
            "combos": list(hk.get("combos", ())),
            "perLayer": hk.get("per_layer", 0.0),
            "anticipationFactor": float(hk.get("anticipation_factor", 1.0)),
            "layers": dict(hk.get("layers") or {}),
            "healerTraits": list(hk.get("healer_traits", ())),
            "excludeTraits": list(hk.get("exclude_traits", ())),
        },
        "schoolBuild": {
            "schools": list(sb.get("schools", ())),
            "factor": float(sb.get("factor", 0.5)),
        },
        "income": {
            "rewardEvery": int(inc["reward_every"]),
            "afterMaxStar": float(inc["after_max_star"]),
            "economyTrait": inc["economy_trait"],
            "exemptTraits": list(inc.get("exempt_traits", ())),
            "exemptFactor": float(inc["exempt_factor"]),
            "exemptOwned": [{"chip": k, "why": v} for k, v in (inc.get("exempt_owned") or {}).items()],
            "late": {k: int(v) for k, v in (inc.get("late") or {}).items()},
            "lateFactor": float(inc["late_factor"]),
            "starlight": {k: float(v) for k, v in (inc.get("starlight") or {}).items()},
            "coins": {k: float(v) for k, v in (inc.get("coins") or {}).items()},
        },
        "sources": {
            name: {"chips": sorted(s.chips), "heroes": sorted(s.heroes)}
            for name, s in db.sources.items()
        },
    }

    ec = r["endless_cycle"]
    ec_delay = ec.get("delay", 3)
    scheme_cfg = r.get("scheme") or {}
    rules.update({
        "scheme": {
            "must": float(scheme_cfg.get("must", 110)),
            "recommend": float(scheme_cfg.get("recommend", 80)),
            "optional": float(scheme_cfg.get("optional", 40)),
            "skip": float(scheme_cfg.get("skip", -60)),
            "target": float(scheme_cfg.get("target", 25)),
            "lock": float(scheme_cfg.get("lock", -60)),
            "unmarkedLookahead": float(scheme_cfg.get("unmarked_lookahead", 10)),
            "sameTierNear": float(scheme_cfg.get("same_tier_near", 3)),
            "incomeDemote": float(scheme_cfg.get("income_demote", 0.5)),
            "lostMinChance": float(scheme_cfg.get("lost_min_chance", 0.2)),
            "lostChanceMinStar": int(scheme_cfg.get("lost_chance_min_star", 2)),
        },
        "endlessCycle": {
            "chip": ec["chip"],
            "delay": {k: int(v) for k, v in ec_delay.items()} if isinstance(ec_delay, dict) else int(ec_delay),
            "starRate": float(ec.get("star_rate", 0.0)),
            "weight": float(ec.get("weight", 0.3)),
        },
        "rarity": {
            "rows": r["rarity"]["rows"],
            "normal": r["rarity"]["normal"],
            "fixed": list(r["rarity"]["fixed"]),
        },
        "picks": {
            "endRound": int(r["picks"]["end_round"]),
            "taskRate": float(r["picks"]["task_rate"]),
            "shop": float(r["picks"]["shop"]),
            "defaultTasks": float(r["picks"]["default_tasks"]),
            "defaultCap": int(r["picks"]["default_cap"]),
            "lateRate": float(r["picks"]["late_rate"]),
            "lateFrom": float(r["picks"]["late_from"]),
            "reach": [float(x) for x in r["picks"]["reach"]],
            "reachTail": float(r["picks"]["reach_tail"]),
        },
        "reroll": {
            "initial": int(r["reroll"]["initial"]),
            "perStar": int(r["reroll"]["per_star"]),
            "endlessCycle": int(r["reroll"]["endless_cycle"]),
        },
        "rerollCost": {"gain": float(r["reroll_cost"]["gain"])},
        "lookahead": {
            "weight": float(la["weight"]),
            "tierWeight": float(la["tier_weight"]),
            "roundAdvance": int(la["round_advance"]),
            "picks": [float(x) for x in la["picks"]],
            "highValue": float(la["high_value"]),
        },
    })
    rules["pool"].update({
        "keywordBoost": float(r["pool"]["keyword_boost"]),
        "leftmost": r["pool"]["leftmost"],
        "rerollLeftmost": r["pool"]["reroll_leftmost"],
        "accumulateClassPoints": bool(r["pool"].get("accumulate_class_points", True)),
    })

    map_info = {}
    for m in db.maps:
        info = db.map_info.get(m)
        if info is None:
            continue
        shares = info.task_level_shares(None)
        by_diff = {}
        for dname in info.task_levels:
            sh = info.task_level_shares(dname)
            if sh:
                by_diff[dname] = [{"level": int(lv), "share": float(p)} for lv, p in sh]
        map_info[m] = {
            "hant": getattr(info, "hant", "") or "",
            "chipTasks": float(info.chip_tasks),
            "progressCap": info.progress_cap,
            "progressCaps": {k: int(v) for k, v in info.progress_caps.items() if v is not None},
            "extremeCap": info.extreme_cap,
            "extremeTasks": info.extreme_tasks,
            "taskLevels": [{"level": int(lv), "share": float(sh)} for lv, sh in shares] if shares else None,
            "taskLevelsByDifficulty": by_diff,
            "limited": bool(info.limited),
            "ended": bool(info.ended),
            "until": info.until,
        }

    map_aliases = {}
    for m, info in map_info.items():
        hant = info.get("hant") or ""
        if hant and hant != m:
            map_aliases[hant] = m

    teammate_rules = []
    for t in db.teammate_rules:
        teammate_rules.append({
            "chips": sorted(t.chips),
            "who": t.who,
            "per": float(t.per),
            "max": t.cap,
            "reason": t.reason,
            "traits": sorted(t.traits),
            "heroes": sorted(t.heroes),
            "minCount": int(t.min_count),
            "selfHeroes": sorted(t.self_heroes),
            "selfTraits": sorted(t.self_traits),
            "short": t.short,
        })

    needs = []
    for hero, n in db.needs.items():
        needs.append({
            "hero": hero,
            "what": n.what,
            "why": n.why,
            "gives": [{"chips": sorted(g.chips), "selfTraits": sorted(g.self_traits)} for g in n.gives],
        })

    local_combos = []
    if not args.no_local:
        known_heroes = set(hero_synergy)
        known_chips = set(chips)
        for c in local_rules.build_combos(args.local_conflicts):
            for h in c["heroes"]:
                if h not in known_heroes:
                    raise SystemExit("本地补充规则引用了不存在的角色: " + h)
            for name in list(c["owned"]) + list(c["chips"]):
                if name not in known_chips:
                    raise SystemExit("本地补充规则引用了不存在的筹码: " + name)
            local_combos.append(c)
        combos.extend(local_combos)

    out = {
        "meta": {
            "source": "astral-chip-compass",
            "dataDate": db.meta.get("data_date", ""),
            "note": "由 tools/convert_data.py 从拾星助手数据（CC BY-SA 4.0）转换；规则释义以原仓库为准" + (
                "；另含本模组本地补充冲突规则 %d 条" % len(local_combos) if local_combos else ""),
            "localRuleCount": len(local_combos),
        },
        "rules": rules,
        "chips": chips,
        "chipAliases": chip_aliases,
        "heroes": heroes,
        "heroAliases": hero_aliases,
        "heroSynergy": hero_synergy,
        "generalRules": [rule_dict(x) for x in db.general_rules()],
        "bigdataRules": [rule_dict(x) for x in db.bigdata_rules],
        "combos": combos,
        "series": series,
        "teammateRules": teammate_rules,
        "needs": needs,
        "traits": dict(db.traits),
        "traitShorts": dict(db.trait_shorts),
        "mapInfo": map_info,
        "mapAliases": map_aliases,
    }

    dst = os.path.abspath(args.out)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    with open(dst, "w", encoding="utf-8", newline="\n") as f:
        json.dump(out, f, ensure_ascii=False, separators=(",", ":"))
    print("wrote", dst, os.path.getsize(dst), "bytes;",
          "chips", len(chips), "heroes", len(heroes), "heroSynergy", len(hero_synergy),
          "combos", len(combos), "(local", len(local_combos), ") series", len(series),
          "teammates", len(teammate_rules), "needs", len(needs),
          "bigdata", len(db.bigdata_rules), "warnings", len(db.warnings))


if __name__ == "__main__":
    main()

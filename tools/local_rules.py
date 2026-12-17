#!/usr/bin/env python3
"""本地补充冲突规则：半血类筹码与回血/治愈类筹码冲突。

拾星助手的通用冲突规则只对带「半血」特性的角色生效，且「缓冲盾牌与半血筹码冲突」
只写了摩西；靠角色规则依赖半血效果的角色（希罗、Z3000、帕帕拉、照）会漏掉回血冲突。
规则配置在 local_conflicts.json，转换数据时由 convert_data.py 合并；对照用例生成脚本
用 inject_local_combos 把同一批规则注入 Python 参考引擎，保持 oracle 一致。
"""
import json
import os


def _default_path():
    return os.path.join(os.path.dirname(os.path.abspath(__file__)), "local_conflicts.json")


def load_spec(path=None):
    with open(path or _default_path(), "r", encoding="utf-8") as f:
        return json.load(f)


def _scale_score(base, factor):
    score = int(round(float(base) * float(factor)))
    if score == 0 and base:
        score = 1 if base > 0 else -1
    return score


def build_combos(path=None):
    spec = load_spec(path)
    heroes = spec.get("halfHpHeroes", [])
    half_chips = spec.get("halfHpChips", [])
    heals = spec.get("healingChips", [])
    out = []
    for h in heroes:
        hero = h["hero"]
        factor = h.get("factor", 1.0)
        skip_healing = set(h.get("excludeHealing", []))
        for half_chip in half_chips:
            for g in heals:
                chip = g["chip"]
                if chip in skip_healing:
                    continue
                why = g.get("why", "获得治愈层数")
                score = _scale_score(g.get("base", -20), factor)
                out.append({
                    "name": "本地补充（%s）：%s 与 %s 冲突" % (hero, half_chip, chip),
                    "owned": [half_chip],
                    "chips": [chip],
                    "score": score,
                    "reason": "已持有「{owned}」：%s 需要生命值不超过一半才生效；%s%s，会让半血效果失效（本模组补充规则）" % (half_chip, chip, why),
                    "heroes": [hero],
                    "traits": [],
                    "exclude": [],
                    "excludeTraits": [],
                })
                out.append({
                    "name": "本地补充（%s）：%s 与 %s 冲突" % (hero, chip, half_chip),
                    "owned": [chip],
                    "chips": [half_chip],
                    "score": score,
                    "reason": "已持有「{owned}」：回血或治愈会把生命值抬回一半以上，%s 的半血效果难以生效（本模组补充规则）" % half_chip,
                    "heroes": [hero],
                    "traits": [],
                    "exclude": [],
                    "excludeTraits": [],
                })
    return out


def inject_local_combos(db, path=None):
    """把本地补充规则注入 Python 参考引擎的 DB（仅供对照用例生成使用）。"""
    from advisor.data import Combo

    combos = []
    for c in build_combos(path):
        combos.append(Combo(
            name=c["name"],
            owned=frozenset(c["owned"]),
            chips=frozenset(c["chips"]),
            score=float(c["score"]),
            reason=c["reason"],
            heroes=frozenset(c["heroes"]),
            traits=frozenset(c["traits"]),
            exclude=frozenset(c["exclude"]),
            exclude_traits=frozenset(c["excludeTraits"]),
        ))
    db.combos = tuple(db.combos) + tuple(combos)
    return len(combos)

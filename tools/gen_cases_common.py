#!/usr/bin/env python3
"""对照用例生成脚本共用的预期字段构造（难度状态、刷新、推荐度等）。"""
from advisor.engine import LOW_NOTE, NORMAL_NOTE, REROLL
from advisor.engine.advice_text import chance_text, reroll_counts, shown_int, shown_percents
from advisor.pool import tie_key

DIFFICULTY_LEVELS = {"普通": "normal", "困难": "hard_only", "噩梦": "nightmare_plus",
                     "疯狂": "nightmare_plus", "极限": "nightmare_plus"}


def state_difficulty_kwargs(name=None, normal=False, level_only=None):
    """State 的难度字段：知道具体难度名 / 只知道档位 / 旧参数（普通开关）。"""
    if name:
        return dict(difficulty="normal" if name == "普通" else None,
                    difficulty_level=DIFFICULTY_LEVELS[name], difficulty_name=name)
    if level_only:
        return dict(difficulty="normal" if level_only == "normal" else None,
                    difficulty_level=level_only, difficulty_name=None)
    return dict(difficulty="normal" if normal else None, difficulty_level=None, difficulty_name=None)


def case_difficulty_fields(name=None, normal=False, level_only=None):
    """写进用例 JSON 的难度输入与预期。"""
    out = {}
    if name:
        out["difficultyName"] = name
        out["isNormalDifficulty"] = (name == "普通")
        out["expectedDifficultyName"] = name
        out["expectedDifficultyLevel"] = DIFFICULTY_LEVELS[name]
        out["expectedIsNormalDifficulty"] = (name == "普通")
    elif level_only:
        out["difficultyLevel"] = level_only
        out["isNormalDifficulty"] = (level_only == "normal")
        out["expectedDifficultyName"] = ""
        out["expectedDifficultyLevel"] = level_only
        out["expectedIsNormalDifficulty"] = (level_only == "normal")
    else:
        out["isNormalDifficulty"] = bool(normal)
    return out


def reroll_tags(adv):
    """参考引擎界面「刷新」理由标签的短句（ui.text.reroll_pills 的前三条口径）。"""
    r = adv.reroll
    if r is None:
        return []
    if isinstance(adv.top, int) and 0 <= adv.top < len(adv.evals):
        best = adv.evals[adv.top]
    else:
        active = [e for e in adv.evals if not e.superseded_by]
        best = max(active, key=lambda e: tie_key(e.total)) if active else None
    tags = []
    free = r.cost < 0.5
    if best is not None:
        name = best.chip.name
        diff = r.value - best.total
        ev = 0.5
        if diff >= ev:
            verdict = "better"
        elif diff <= -ev:
            verdict = "worse"
        elif tie_key(r.value) > tie_key(best.total):
            verdict = "even_better"
        elif tie_key(r.value) < tie_key(best.total):
            verdict = "even_worse"
        else:
            verdict = "even"
        if verdict == "better":
            tags.append("预计优于" + name)
        elif verdict == "worse":
            tags.append("预计不如" + name)
        elif verdict == "even_better":
            tags.append("与" + name + "相当（略优）")
        elif verdict == "even_worse":
            tags.append("与" + name + "相当（略差）")
        else:
            tags.append("与" + name + "相当")
        shown = shown_int(r.p_better)
        if diff <= -ev:
            conflict = shown >= 50
        elif diff >= ev:
            conflict = shown < 50
        else:
            conflict = False
        hidden = conflict or (abs(diff) < ev and (shown <= 20 or shown >= 80))
        if not hidden:
            tags.append(f"{chance_text(r.p_better)} 概率刷出优于{name}的筹码")
    if not free:
        tags.append("消耗 1 次刷新")
    else:
        kept, spare, need = reroll_counts(r)
        if kept > 0 and spare > 0:
            tags.append(f"留 {kept} 次，多出 {spare} 次不必留")
        elif need > 0:
            tags.append("之后几乎无需保留刷新")
        else:
            tags.append("之后无需保留刷新")
    return tags


def expected_reroll(adv):
    r = adv.reroll
    if r is None:
        return None
    shares = shown_percents(adv)
    return {
        "value": r.value,
        "expected": r.expected,
        "cost": r.cost,
        "p_better": r.p_better,
        "percent": r.percent,
        "shownPercent": shares.get(-1, 0),
        "isTop": adv.best == REROLL,
        "chain": r.chain,
        "kept": r.kept,
        "spare": r.spare,
        "need": r.need,
        "known": bool(r.known),
        "tags": reroll_tags(adv),
    }


def expected_notes(adv):
    return [n for n in adv.notes if n in (LOW_NOTE, NORMAL_NOTE)]

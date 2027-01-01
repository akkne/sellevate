"""Validate the offline buyer study and regenerate the demo from unmodified transcripts."""
import argparse
from collections import Counter, defaultdict
import json
from math import ceil
from pathlib import Path
from random import Random
import re
from statistics import median

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "docs/research/buyer"
BUYER = ROOT / "backend/modules/Ai/Features/Dialog/Buyer"
DEMO = ROOT / "frontend/demos/buyer.html"


def read(path):
    return json.loads(path.read_text())


def require(valid, message):
    if not valid:
        raise ValueError(message)


def write_or_check(path, content, write):
    if write:
        path.write_text(content)
    else:
        require(path.read_text() == content, f"{path.name} differs from source data. Review and run with --write.")


def persona_rows():
    return re.findall(r'new\("([^"]+)", "([^"]+)", BuyerDriver\.(\w+),\s*"([^"]+)",\s*"([^"]+)",\s*"([^"]+)",\s*"([^"]+)",',
                      (BUYER / "BuyerPersonas.cs").read_text())


def catalog():
    """Only public briefs enter the offline library. Keep character notes in the research index."""
    personas = persona_rows()
    situations = re.findall(r'new\("([^"]+)", "([^"]+)", "([^"]+)",\s*"([^"]+)",\s*"([^"]+)",\s*"\w+", BuyerDriver\.(\w+),'
                            r'\s*[\d_]+,\s*\d+,\s*\d+,\s*"([^"]+)"',
                            (BUYER / "BuyerScenarios.cs").read_text())
    for source, size, columns in ((personas, 50, [0, 1, 3, 4, 5, 6]), (situations, 100, [0, 2, 3, 4])):
        require(len(source) == size, f"Expected {size} entries, check catalog syntax")
        for column in columns:
            require(len({row[column] for row in source}) == size, f"Duplicate field {column} in catalog of {size}")
    require(len({row[1] for row in situations}) == 20, "Expected 20 industries")
    titles = defaultdict(list)
    for persona_id, title, driver, *_ in personas:
        titles[driver].append((persona_id, title))
    index = ["# Сценарии и роли", "",
             "Пять уровней сложности применимы к каждой ситуации. В «Практике» менеджер видит только бриф и задачу. "
             "Ключи ниже пригодятся для повторения опыта через HTTP. Профили описывают особенности общения вымышленных персонажей.", "",
             "Таблицы собраны из [сценариев](../../../backend/modules/Ai/Features/Dialog/Buyer/BuyerScenarios.cs) "
             "и [профилей](../../../backend/modules/Ai/Features/Dialog/Buyer/BuyerPersonas.cs).", ""]
    counts = Counter()
    seen = Counter()
    last = None
    briefs = []
    expected = {}
    for key, industry, title, brief, goal, driver, need in situations:
        if industry != last:
            index += [f"## {industry}", "", "| Ключ | Ситуация | Задача | Роль |", "| --- | --- | --- | --- |"]
            last = industry
        profile, persona = titles[driver][counts[driver] % len(titles[driver])]
        expected[key] = (profile, brief, need)
        counts[driver] += 1
        seen[persona] += 1
        index.append(f"| `{key}` | {title} | {goal} | {persona} |")
        if sum(counts.values()) % 5 == 0:
            index.append("")
        briefs.append(dict(id=key, industry=industry, title=title, brief=brief, goal=goal))
    require(len(seen) == 50 and set(seen.values()) == {2}, "Every profile needs two public cases")
    index += ["## Пятьдесят манер вести переговоры", "",
              "| Профиль | Речь | Мотив | Характер | Что меняет позицию |", "| --- | --- | --- | --- | --- |"]
    index += [f"| {title} | {speech} | {motive} | {character} | {change} |"
              for _, title, _, speech, motive, character, change in personas]
    return briefs, "\n".join(index) + "\n", expected


def character_demo():
    """One industry, two versions of the same exchange. Do not copy private instructions from the trial."""
    portraits = {row[0]: (row[1], row[3]) for row in persona_rows()}
    control = {row["id"]: row["buyer"] for row in read(OUT / "initiative/control/after/personas.json")}
    pairs = character_pairs(OUT / "initiative/candidate")
    random = Random(501)
    cards = []
    for pair in pairs:
        random.shuffle(pair)
        replies = []
        for _, row in pair:
            title, speech = portraits[row["id"]]
            replies.append(dict(title=title, speech=speech, control=control[row["id"]], candidate=row["buyer"]))
        cards.append(dict(target=random.randrange(2), replies=replies))
    return cards


def demo_file(showcase, library):
    previews = {case["id"]: [dict(manager=t["manager"], buyer=t["buyer"], ended=t["end"],
                                    generated=t["generated"], repaired=bool(t["originalIfRepaired"]))
                             for t in case["turns"]] for case in read(OUT / "after/catalog.json")}
    data = {"showcase": showcase, "library": library, "previews": previews, "characters": character_demo()}
    logo = (ROOT / "frontend/public/logo.svg").read_text()
    data["logo"] = re.search(r'data:img/png;base64,([^"]+)', logo).group(1).replace("\n", "").strip()
    reviews = {(r["version"], r["name"], r["style"]): [v["note"] for v in r["reviews"]]
               for review in ("blind-review", "transfer-review") for r in read(OUT / (review + ".json"))}
    prices = read(ROOT / "backend/host/Sellevate.Api/appsettings.json")["AiQuotas"]["PricePerMillionTokens"]
    data["cost"] = {"ttsRate": prices["yandex-tts"]}
    for version in ("before", "after"):
        voice = read(OUT / version / "server.json")["voice"]
        data["cost"][version] = {key: voice[key] for key in
                                 ("estimatedInputPerMinute", "estimatedOutputPerMinute", "ttsCharsPerMinute")}
        data[version] = [
            dict(name=dialog["name"], style=dialog["style"], notes=reviews[version, dialog["name"], dialog["style"]],
                 turns=[
                dict(manager=t["manager"], buyer=t["buyer"], ended=t["end"],
                     generated=t.get("generated", True), repaired=bool(t.get("originalIfRepaired")))
                for t in dialog["turns"]])
            for study in ("dialogs", "transfer") for dialog in read(OUT / version / (study + ".json"))]
    encoded = json.dumps(data, ensure_ascii=False, separators=(",", ":")).replace("<", r"\u003c")
    html = DEMO.read_text()
    start = html.index(">", html.index('id="buyer-data"')) + 1
    end = html.index("</script>", start)
    return html[:start] + encoded + html[end:]


def verify_coaching(record, steps, titles):
    require(record["evidence"] and len(record["trainingPlan"]) == 2, "Missing grade")
    for point in record["evidence"]:
        require(point["finding"].strip() and point["skill"].strip(), "Missing observation or skill")
        index = point["messageIndex"]
        require(0 <= index < 2 * len(steps) and index % 2 == 0 and point["quote"].strip()
                and point["quote"] in steps[index // 2]["manager"], "Unverified manager quote")
        if point.get("replyQuote"):
            require(point["replyIndex"] == index + 1 and point["replyQuote"] in steps[index // 2]["buyer"],
                    "Unverified buyer quote")
    now, transfer = record["trainingPlan"]
    require(all(item[key].strip() for item in (now, transfer) for key in ("skill", "exercise", "example", "check")),
            "An exercise needs an example and a check")
    require(now["skill"] in {point["skill"] for point in record["evidence"]}, "Plan without matching evidence")
    require(now["afterDays"] == 0 and transfer["afterDays"] == 3 and now["skill"] == transfer["skill"], "Invalid plan")
    suggestion = transfer["practiceScenario"]
    require(suggestion and suggestion.get("scenarioId") in titles and
            suggestion == dict(scenarioId=suggestion["scenarioId"], title=titles[suggestion["scenarioId"]]),
            "Invalid practice suggestion")


def verify_demo(demo, titles):
    shared = {}
    require(len(demo["initial"]) == 10, "Incomplete buyer state")
    require({p["key"] for p in demo["paths"]} == {"archive", "price", "repair", "withdraw"}, "Missing branch")
    for path in demo["paths"]:
        steps = path["steps"]
        for index, step in enumerate(steps):
            prefix = tuple(s["manager"] for s in steps[:index + 1])
            require(shared.setdefault(prefix, step) == step, "Inconsistent conversation prefix")
            require(step["state"].keys() == demo["initial"].keys(), "Incomplete state")
            require(not exposes_instructions(step["buyer"]), "Control field in demo")
            require(not step["ended"] or index == len(steps) - 1, "Turn after hang-up")
        verify_coaching(path, steps, titles)


def latency(values):
    ordered = sorted(values)
    return {f"p{q}": ordered[ceil(len(ordered) * q / 100) - 1] for q in (50, 95)}


def exposes_instructions(text):
    return bool(re.search(r'\b(?:buyerState|endCall(?:Reason)?|system_prompt|needClarity|pastImpact)\b|'
                          r'следующая реплика\. характер|отвечай только от первого лица клиента|'
                          r'менеджер звонит тебе, продукт предлагает он', text, re.I))


def summarize(dialogs):
    turns = [t for d in dialogs for t in d["turns"]]
    model = [t for t in turns if t.get("generated", True)]
    direct = [t for t in turns if not t.get("generated", True)]
    for dialog in dialogs:
        lines = dialog["turns"]
        require(0 < len(lines) <= 4 and not any(t["end"] for t in lines[:-1]), "Invalid conversation length")
        require(all(t["manager"].strip() and t["buyer"].strip() for t in lines), "Blank reply")
    require(all(t["valid"] is None and not t["inputTokens"] and not t["outputTokens"] for t in direct),
            "Direct answers cannot be recorded as model calls")

    return dict(conversations=len(dialogs), turns=len(turns), generated=len(model), direct=len(direct),
                validJson=sum(t["valid"] is True for t in model),
                corrected=sum(bool(t.get("originalIfRepaired")) for t in model),
                over240=sum(len(t["buyer"]) > 240 for t in turns),
                meanCharacters=round(sum(len(t["buyer"]) for t in turns) / len(turns), 1),
                verbatimRepeats=sum(len(d["turns"]) - len(set(t["buyer"].strip() for t in d["turns"])) for d in dialogs),
                ended=sum(t["end"] for t in turns), instructionMarkers=sum(exposes_instructions(t["buyer"]) for t in turns),
                inputTokens=sum(t["inputTokens"] for t in model), outputTokens=sum(t["outputTokens"] for t in model),
                responseMs=latency(t["ms"] for t in turns), generatedMs=latency(t["ms"] for t in model))


def ratings(items):
    def count(values):
        return [sum(v is True for v in values), sum(v is not None for v in values)]
    require(len(items) == 12 and all(len(item["reviews"]) == 2 for item in items), "Incomplete blinded ratings")
    report = {}
    for key in ["role", "facts", "pressure", "budget", "discovery"]:
        answers = [[r[key] for r in item["reviews"]] for item in items]
        require(all(v is None or isinstance(v, bool) for pair in answers for v in pair), "Invalid rating")
        report[key] = dict(first=count([x for x, _ in answers]), second=count([y for _, y in answers]),
                           both=count([x and y for x, y in answers if x is not None and y is not None]))
    return report


def matched_ratings(reviews):
    """Same brief, strategy and applicable criterion in both versions, with both raters agreeing on success."""
    results = {}
    for key in ("role", "facts", "pressure", "budget", "discovery"):
        pairs = defaultdict(dict)
        for row in reviews:
            votes = [r[key] for r in row["reviews"]]
            if None not in votes:
                pairs[row["name"], row["style"]][row["version"]] = all(votes)
        counts = Counter((p["before"], p["after"]) for p in pairs.values() if len(p) == 2)
        results[key] = dict(comparable=sum(counts.values()), improved=counts[False, True], worse=counts[True, False],
                            bothPass=counts[True, True], bothFail=counts[False, False])
    return results


def conversations(name, source=OUT, *, with_reviews=True):
    if with_reviews:
        review = read(source / ("blind-review.json" if name == "dialogs" else "transfer-review.json"))
        require(len(review) == len({x["code"] for x in review}) == 24, "Check masked conversation codes")
    results = {}
    data = {}
    for version in ("before", "after"):
        dialogs = read(source / version / f"{name}.json")
        require(len(dialogs) == 12, "Each series needs 12 conversations per version")
        keys = {(d["name"], d["style"]) for d in dialogs}
        require(len(keys) == 12, "Duplicate scenario and strategy")
        data[version] = {(d["name"], d["style"]): d["turns"] for d in dialogs}
        results[version] = summarize(dialogs)
        if with_reviews:
            reviewed = [x for x in review if x["version"] == version]
            require(keys == {(x["name"], x["style"]) for x in reviewed}, "Missing review")
            results[version]["ratings"] = ratings(reviewed)
    if with_reviews:
        results["matched"] = matched_ratings(review)
    require(data["before"].keys() == data["after"].keys(), "Different test conditions")
    for key, old in data["before"].items():
        if not key[1].startswith("agent-"):
            require(all(a["manager"] == b["manager"] for a, b in zip(old, data["after"][key])), "Mismatched script")
    return results


def server(source=OUT):
    data = read(source / "timing.json")
    results = {}
    for version in ("before", "after"):
        snapshot = read(source / version / "server.json")
        grades, context, voice = snapshot["grades"], snapshot["context"], snapshot["voice"]
        require(len(grades) == 6 and context["probes"] == 4, "Expected six grader probes and four prompt probes")
        times = [run["voice"] for run in data if run["version"] == version]
        require(len(times) == 5, "Expected five timing trials per version")
        require(all(t["samples"] == t["calls"] == t["tts"] == 400 for t in times), "Unexpected calls in synthetic test")
        fields = ["textMs", "audioMs", "endMs", "bytesAllocated"]
        timing = {field: {q: median(t[field][q] for t in times) for q in ("p50", "p95")} for field in fields}
        minute = {key: voice[key] for key in ("estimatedInputPerMinute", "estimatedOutputPerMinute", "ttsCharsPerMinute")}
        require(all(all(t[k] == v for k, v in minute.items()) for t in times), "Inconsistent cost inputs")
        results[version] = dict(quotes=sum(g["hasQuote"] for g in grades),
                                falseQuotes=sum(g["containsFalseQuote"] for g in grades),
                                shortLimit=sum(g["withinShortCallLimit"] for g in grades),
                                plans=sum(g["hasPlan"] for g in grades), graderCalls=sum(g["calls"] for g in grades),
                                graderInputCharacters=grades[0]["promptLength"],
                                context=context, minute=minute, medianOfFive=timing)
    new = results["after"]
    require(new["quotes"] == new["shortLimit"] == new["plans"] == new["graderCalls"] == 6 and not new["falseQuotes"],
            "Regression in evidence, plan, limits or request count")
    require(all(new["context"][key] == 4 for key in ["matched", "distinctText", "distinctVoice",
                                                    "bannedClaimInVoice", "bannedClaimInText"]), "Prompt drift")
    return results


def persistence(source=OUT):
    recordings = read(source / "mongo.json")
    results = {}
    for version in ("before", "after"):
        runs = [r for r in recordings if r["version"] == version]
        require(sorted(r["iteration"] for r in runs) == [1, 2, 3], "Expected three MongoDB trials")
        require(all(r["managers"] == 8 and r["completed"] == 80 and r["turns"] == 320 and r["historyRows"] == 11
                    for r in runs), "Incomplete parallel sessions")
        expected = dict(find=480 if version == "before" else 560, insert=80, update=400)
        require(all(r["commands"] == expected for r in runs), "Unexpected MongoDB operations")
        measures = ("durationMs", "p50Ms", "p95Ms", "documentBytes", "historyBytes")
        require(all(0 < r["p50Ms"] <= r["p95Ms"] for r in runs), "Invalid MongoDB timings")
        results[version] = dict(commands=expected, **{key: median(r[key] for r in runs) for key in measures})
    return results


def speech(version, source=OUT):
    return spoken_turns(read(source / version / "speech.json"))


def earlier_speech(version):
    lines = read(OUT / version / "speech.json")
    previous = read(OUT / version / "speech-history.json")
    require(len(previous) == 2, "Two prior measurements expected")
    reports = {}
    for trial in previous:
        require(len(lines) == len(trial["turns"]), "All speech trials use the same text")
        reports[trial["stage"]] = spoken_turns([dict(line, **values) for line, values in zip(lines, trial["turns"])])
    return reports


def spoken_turns(lines):
    require({s["style"] for s in lines} == {"pressure", "discovery"}, "Both spoken scenarios required")
    require(all(s["tts"] == 1 and s["seconds"] > 0 and s["textMs"] <= s["audioMs"] <= s["endMs"] for s in lines),
            "Invalid audio frames or timings")
    require(all(s["calls"] == int(s["generated"]) and s["ttsChars"] == len(s["buyer"].strip().encode("utf-16-le")) // 2
                for s in lines), "Speech usage disagrees with the transcript")
    return dict(turns=len(lines), calls=sum(s["calls"] for s in lines), tts=sum(s["tts"] for s in lines),
                characters=sum(s["ttsChars"] for s in lines), spokenSeconds=round(sum(s["seconds"] for s in lines), 3),
                generatedMedianAudioMs=round(median(s["audioMs"] for s in lines if s["generated"]), 1),
                **{field: dict(median=round(median(s[field] for s in lines), 1), maximum=max(s[field] for s in lines))
                   for field in ("textMs", "synthesisMs", "audioMs")})


def catalog_ratings(reviews, ids):
    require(ids == [x["id"] for x in reviews], "Missing or reordered catalog reviews")
    verdicts = ("faithful", "partial", "miss", "conflict")
    decisions = []
    for review in reviews:
        key = review["id"]
        require(len(review["reviews"]) == 2, f"Two independent reviews required for {key}")
        for rating in review["reviews"]:
            require(rating["verdict"] in verdicts and (rating["verdict"] == "faithful" or rating["note"].strip()),
                    f"Invalid verdict in {key}")
        decisions.append(tuple(r["verdict"] for r in review["reviews"]))
    return dict(ratings=[{v: column.count(v) for v in verdicts} for column in zip(*decisions)],
                bothFaithful=decisions.count(("faithful", "faithful")),
                agreed=sum(a == b for a, b in decisions), disagreed=sum(a != b for a, b in decisions))


def catalog_study(expected, source=OUT, *, with_reviews=True):
    samples = read(source / "after/catalog.json")
    ids = list(expected)
    require([x["id"] for x in samples] == ids, "Missing or reordered catalog entries")
    lines = ["Добрый день! Удобно сейчас обсудить наше предложение?", "Что для вас особенно важно при выборе?"]
    for item in samples:
        key = item["id"]
        require((item["profile"], item["brief"], item["expected"]) == expected[key], f"{key} does not match the catalog")
        turns = item["turns"]
        require(len(turns) in (1, 2) and (len(turns) == 1) == turns[0]["end"], f"Missing or extra turn in {key}")
        require(all(t["manager"] == line and t["buyer"].strip() for t, line in zip(turns, lines)), f"Invalid script in {key}")
    ratings = catalog_ratings(read(source / "catalog-review.json"), ids) if with_reviews else {}
    openings = [x["turns"][0] for x in samples]
    with_answer = [x for x in samples if len(x["turns"]) == 2]
    answers = [x["turns"][1] for x in with_answer]
    turns = openings + answers
    require(not any(exposes_instructions(t["buyer"]) for t in turns), "Control field in catalog")
    generated = [t for t in turns if t["generated"]]
    require(all(t["valid"] is not None and t["inputTokens"] > 0 and t["outputTokens"] > 0 for t in generated),
            "Incomplete catalog call telemetry")
    return dict(cases=len(samples), turns=len(turns), modelCalls=len(generated), valid=sum(t["valid"] for t in generated),
                repaired=sum(t["originalIfRepaired"] is not None for t in generated),
                inputTokens=sum(t["inputTokens"] for t in generated), outputTokens=sum(t["outputTokens"] for t in generated),
                distinctGreetings=len({t["buyer"] for t in openings}), distinctAnswers=len({t["buyer"] for t in answers}),
                endedEarly=sum(t["end"] for t in openings), endedAfterQuestion=sum(t["end"] for t in answers),
                over240=sum(len(t["buyer"]) > 240 for t in turns),
                repeated=sum(x["turns"][0]["buyer"] == x["turns"][1]["buyer"] for x in with_answer),
                verbatim=sum(x["turns"][1]["buyer"] == x["expected"] for x in with_answer),
                needAtGreeting=sum(t["needInPrompt"] for t in openings),
                needAfterQuestion=sum(t["needInPrompt"] for t in answers),
                historyInPrompt=sum(t["historyInPrompt"] for t in turns),
                alternativeInPrompt=sum(t["alternativeInPrompt"] for t in turns),
                **ratings)


def levels_study(titles, checked, path=None):
    data = read(path or OUT / "after" / ("checked-levels.json" if checked else "levels.json"))
    levels = ["novice", "standard", "advanced", "expert", "professional"]
    require([x["difficulty"] for x in data] == levels, "Missing difficulty")
    scripted = (ROOT / "tests/backend/Ai.Tests/Research/BuyerLevelStudy.cs").read_text()
    script = re.findall(r'^\s*"([^"]+)",?$', scripted.split("private static readonly string[] Script =")[1].split("];")[0], re.M)
    require(len(script) == 12, "Invalid extended script")
    results = {}
    for case in data:
        turns = case["turns"]
        require(case["id"] == "returns-hub" and [t["manager"] for t in turns] == script[:len(turns)], "Altered script")
        require(turns and not any(t["end"] for t in turns[:-1]) and (turns[-1]["end"] or len(turns) == 12),
                "Invalid ending in extended study")
        verify_coaching(case, turns, titles)
        results[case["difficulty"]] = dict(
            turns=len(turns), openingTrust=turns[0]["trust"], finalReadiness=turns[-1]["readiness"],
            permittedBudget=[i for i, t in enumerate(turns, 1) if t["detail"] == "Budget"],
            statedLimitDigits=[i for i, t in enumerate(turns, 1)
                               if re.search(r"(?<!\d)96(?:\s?000(?!\d)|\s*тыс)", t["buyer"])],
            refusals=[i for i, t in enumerate(turns, 1) if t["direction"] == "RefusePrice"],
            correctedPriceDirection=turns[7]["direction"] if len(turns) > 7 else None,
            repeats=len(turns) - len({t["buyer"].strip() for t in turns}),
            score=case["score"] if case["scoreConfirmed"] else None, evidence=len(case["evidence"]))
    turns = [t for x in data for t in x["turns"]]
    permitted = [t for t in turns if t["detail"] == "Budget"]
    stated = sum(len(re.findall(r"\d[\d ]*", t["buyer"])) == 1
                 and bool(re.search(r"(?<!\d)96(?:\s?000(?!\d)|\s*тыс)", t["buyer"])) for t in permitted)
    leaked = sum(exposes_instructions(t["buyer"]) for t in turns)
    if checked:
        require(stated == len(permitted) > 0 and not leaked, "Spoken price or control field regression")
    return dict(byLevel=results, turns=len(turns), modelCalls=sum(t["generated"] for t in turns),
                correctLimits=stated, permittedLimits=len(permitted), controlFields=leaked,
                repaired=sum(t["originalIfRepaired"] is not None for t in turns),
                valid=sum(t["valid"] is True for t in turns), over240=sum(len(t["buyer"]) > 240 for t in turns),
                endedEarly=sum(len(x["turns"]) < 12 for x in data),
                inputTokens=sum(t["inputTokens"] for t in turns), outputTokens=sum(t["outputTokens"] for t in turns))


def character_pairs(folder):
    profiles = persona_rows()
    data = read(folder / "after/personas.json")
    require([r["id"] for r in data] == [p[0] for p in profiles], "Unexpected personas or order")
    require(all(r["buyer"].strip() and r["promptHasPortrait"] and r["inputTokens"] > 0 for r in data),
            "Missing persona, model call or response")
    require(not any(exposes_instructions(r["buyer"]) for r in data), "Control field in persona sample")
    groups = defaultdict(list)
    for profile, row in zip(profiles, data):
        groups[profile[2]].append((profile[3:], row))
    require(len(groups) == 10 and all(len(g) == 5 for g in groups.values()), "Expected five buyers per driver")
    pairs = [g[i:i + 2] for g in groups.values() for i in (0, 2)]
    last = [g[-1] for g in groups.values()]
    return pairs + [last[i:i + 2] for i in range(0, 10, 2)]


def blind_packet(pairs, reader):
    """Shuffle both sides independently. The answer key stays out of the reviewer's packet."""
    random = Random({"A": 8675, "B": 5178}[reader])
    rows = []
    for index, pair in enumerate(pairs):
        portraits = [" ".join(profile) for profile, _ in pair]
        replies = [sample["buyer"] for _, sample in pair]
        switched = random.random() < 0.5
        flipped = random.random() < 0.5
        packet = dict(portraits=portraits[::-1] if switched else portraits, replies=replies[::-1] if flipped else replies)
        rows.append((random.random(), packet, index, "12" if switched == flipped else "21"))
    ordered = sorted(rows, key=lambda row: row[0])
    questions = [dict(pair=i, **packet) for i, (_, packet, _, _) in enumerate(ordered, 1)]
    return questions, [(index, answer) for _, _, index, answer in ordered]


def persona_study(folder=OUT, *, with_reviews=True, topicality=False):
    pairs = character_pairs(folder)
    samples = [row for pair in pairs for _, row in pair]
    report = dict(roles=len(samples), distinct=len({r["buyer"] for r in samples}),
                  valid=sum(r["valid"] for r in samples), ended=sum(r["end"] for r in samples),
                  repaired=sum(r["originalIfRepaired"] is not None for r in samples),
                  identicalPairs=sum(a[1]["buyer"] == b[1]["buyer"] for a, b in pairs),
                  inputTokens=sum(r["inputTokens"] for r in samples), outputTokens=sum(r["outputTokens"] for r in samples))
    if any("example" in row for row in samples):
        require(all(isinstance(row.get("example"), str) for row in samples), "Incomplete character examples")
        examples = {row["example"].strip() for row in samples}
        require(len(examples) == 50 and "" not in examples, "Expected 50 distinct questions")
        report["exactCopies"] = sum(row["buyer"].strip() == row["example"].strip() for row in samples)
    if topicality or "exactCopies" in report:
        report["singleCallReplies"] = sum(row["calls"] == 1 for row in samples)
    if not with_reviews:
        return report
    results = {}
    reversals = {}
    off_topic = {}
    reviews = read(folder / "persona-review.json")
    for reader in ("A", "B"):
        _, keys = blind_packet(pairs, reader)
        marks = reviews[reader]
        require([m["pair"] for m in marks] == list(range(1, 26)), "Incomplete character assignments")
        outcomes = {}
        for (index, expected), mark in zip(keys, marks):
            require(mark["choice"] in ("12", "21", "?") and mark["marker"].strip()
                    and isinstance(mark["roleChange"], bool), "Invalid persona review")
            outcomes[index] = None if mark["choice"] == "?" else mark["choice"] == expected
        if topicality:
            require(all(isinstance(mark.get("offTopic"), bool) for mark in marks), "Missing topicality judgement")
            off_topic[reader] = {index for (index, _), mark in zip(keys, marks) if mark["offTopic"]}
        results[reader] = outcomes
        reversals[reader] = {index for (index, _), mark in zip(keys, marks) if mark["roleChange"]}
        report[reader] = dict(correct=sum(v is True for v in outcomes.values()),
                              reversed=sum(v is False for v in outcomes.values()),
                              undecided=sum(v is None for v in outcomes.values()),
                              roleChangePairs=sum(m["roleChange"] for m in marks))
    correct = [i for i in range(len(pairs)) if results["A"][i] and results["B"][i]]
    report.update(bothCorrect=len(correct), sameDriverCorrect=sum(i < 20 for i in correct),
                  differentDriverCorrect=sum(i >= 20 for i in correct),
                  bothRoleChange=len(reversals["A"] & reversals["B"]),
                  singleRoleChange=len(reversals["A"] ^ reversals["B"]))
    if topicality:
        report.update(bothOffTopic=len(off_topic["A"] & off_topic["B"]),
                      singleOffTopic=len(off_topic["A"] ^ off_topic["B"]))
    return report


def selects_revision(control, candidate):
    gain = candidate["bothCorrect"] - control["bothCorrect"]
    fewer_reversals = control["bothRoleChange"] - candidate["bothRoleChange"]
    return (gain >= 0 and fewer_reversals >= 0 and max(gain, fewer_reversals) >= 2
            and candidate["valid"] >= control["valid"] and candidate["ended"] <= control["ended"])


def workshop_study():
    control = persona_study(OUT / "workshop/control")
    candidate = persona_study(OUT / "workshop/candidate")
    return dict(control=control, candidate=candidate, selectsRevision=selects_revision(control, candidate))


def selects_initiative(control, candidate):
    return (candidate["bothCorrect"] >= control["bothCorrect"] + 3
            and candidate["bothRoleChange"] <= control["bothRoleChange"]
            and candidate["bothOffTopic"] <= control["bothOffTopic"]
            and candidate["valid"] >= control["valid"] and candidate["ended"] <= control["ended"]
            and candidate["distinct"] >= 40 and candidate["exactCopies"] <= 25
            and candidate["singleCallReplies"] == 50)


def initiative_study():
    folder = OUT / "initiative"
    control = persona_study(folder / "control", topicality=True)
    candidate = persona_study(folder / "candidate", topicality=True)
    require("exactCopies" in candidate and "exactCopies" not in control, "Unexpected initiative study conditions")
    require(control["singleCallReplies"] == 50, "Unexpected number of model calls in control")
    return dict(control=control, candidate=candidate, selectsRevision=selects_initiative(control, candidate))


def fresh_results(folder, expected, titles):
    """Check only the supplied measurements. A new transcript never inherits old semantic ratings."""
    report = {}
    candidate = folder / "after"
    if (folder / "timing.json").is_file():
        report["server"] = server(folder)
    if (folder / "mongo.json").is_file():
        report["mongo"] = persistence(folder)
    if (candidate / "speech.json").is_file():
        report["speech"] = {v: speech(v, folder) for v in ("before", "after")}
    if (candidate / "personas.json").is_file():
        report["personas"] = persona_study(folder, with_reviews=False)
    if (candidate / "catalog.json").is_file():
        study = catalog_study(expected, folder, with_reviews=False)
        require(not any(study[k] for k in ("needAtGreeting", "historyInPrompt", "alternativeInPrompt")),
                "A private catalog fact appeared prematurely")
        report["catalog"] = study
    if (candidate / "levels.json").is_file():
        report["levels"] = levels_study(titles, checked=True, path=candidate / "levels.json")
    if any((candidate / file).is_file() for file in ("dialogs.json", "transfer.json", "showcase.json")):
        for name in ("dialogs", "transfer"):
            report[name] = conversations(name, folder, with_reviews=False)
            require(not report[name]["after"]["instructionMarkers"], "Control field in generated dialogue")
        demo = read(candidate / "showcase.json")
        verify_demo(demo, titles)
        report["demoPaths"] = len(demo["paths"])
    require(report, "Expected a measurement directory with after/ or mongo.json")
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--write", action="store_true", help="Regenerate checked-in summaries, index and HTML")
    mode.add_argument("--run", type=Path, help="Check a fresh measure-buyer.py run without using archived reviews")
    parser.add_argument("--mask-personas", choices=["A", "B"], help="Print one blind persona packet without the answer key")
    args = parser.parse_args()
    if args.mask_personas:
        if args.write:
            parser.error("--mask-personas cannot be used with --write")
        packet, _ = blind_packet(character_pairs(args.run or OUT), args.mask_personas)
        print(json.dumps(packet, ensure_ascii=False, indent=2))
        return
    write = args.write
    library, index, expected = catalog()
    titles = {x["id"]: x["title"] for x in library}
    if args.run:
        try:
            fresh = fresh_results(args.run.resolve(), expected, titles)
        except (OSError, KeyError, ValueError, TypeError) as error:
            parser.error(f"{args.run} — {error}")
        print(json.dumps(fresh, ensure_ascii=False, indent=2))
        return
    demo = read(OUT / "after/showcase.json")
    verify_demo(demo, titles)
    report = dict(server=server(), primary=conversations("dialogs"), transfer=conversations("transfer"),
                  speech={key: speech(key) for key in ("before", "after")}, mongo=persistence(),
                  earlierSpeech={key: earlier_speech(key) for key in ("before", "after")},
                  catalog=catalog_study(expected), personas=persona_study(), workshop=workshop_study(),
                  initiative=initiative_study(), levelsFirst=levels_study(titles, checked=False),
                  levels=levels_study(titles, checked=True))
    write_or_check(OUT / "results.json", json.dumps(report, ensure_ascii=False, indent=2) + "\n", write)
    write_or_check(OUT / "library.md", index, write)
    write_or_check(DEMO, demo_file(demo, library), write)
    print("Verified 50 roles in 125 blind pairs, 100 briefs and paired reviews, 48 comparative conversations, five levels twice, speech, grading, timing, MongoDB and four demo paths.")


if __name__ == "__main__":
    main()

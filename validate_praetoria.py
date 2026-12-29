#!/usr/bin/env python3
"""
Praetoria content validator (pre-flight, before `dotnet run --project src/Tools -- validate`).

Replicates the engine's documented load-time gates from CONTENT_GUIDE.md so authors catch
errors locally. Checks events (logic+text pairing, tokens, vocab, flag-chains), holdings
(ids, resources, requires-targets, §17 dominance), and scenarios (refs, bonds, vocab).

USAGE:
    python3 validate_praetoria.py                # validates split files under ./content/
    python3 validate_praetoria.py bundle.json    # validates a single merged bundle

Both modes tolerate JSONC (// and /* */ comments, trailing commas) — the same dialect the
engine's loader accepts. Exit code 0 = clean, 1 = errors. Run after every batch.
"""
import json, re, sys, glob, os

COND={"deed","sameHouse","office","ventures","topRank","origin","warLead","holding","rankYears","peaceTerm","price","academy","cohort","all","any","not","const","worldFlag","charFlag","relationship","bond","skill","trait","rank","turn","counter","resource","sphere","title","claim","age","track","era","fleetStrength","atWar","bloc","sex","eventFired","wealth","deposit","inLine","buried","outlived","parents"}
EFF={"deed","law","rush","unlit","road","upheaval","ruse","readiness","hullComesOver","capitalTerms","siegeClock","takeAim","sellAtMarket","sellVentures","returnTheft","lend","peaceTerms","setUpbringing","takeIn","caught","leaveHouse","courtship","marriage","beginCourtship","setWorldFlag","setCharFlag","adjustRelationship","addBond","adjustSkill","adjustStress","loadTorpedoes","adjustCounter","addTrait","advanceCareer","adjustResource","grantClaim","revokeClaim","adjustLegitimacy","adjustNation","setTitle","succeed","kill","declareWar","makePeace","joinBloc","log","note"}
TIERS={"ambient","situation","setpiece"}; POOLS={"influence","treasury","agents"}
RES={"credits","materials","manpower","influence","exotics","helium3","rare_earths","isotopes"}; BONDS={"none","blood","sworn","marriage"}; ERAS={"fractured_stars","imperium"}
SPHERES={"navy","treasury","senate"}; TITLES={"landless","knight","baron","count","duke","archduke","emperor"}
# the fields a {role.field} token may name (src/Core/Events/TextRenderer.cs, docs/CONTENT_GUIDE.md "Tokens"): the name, the given
# name, the house, the ranks, the pronouns by the person's sex (a capital opens a sentence), and how the person stands to you
TOKEN_FIELDS={"name","first","house","rank","rankName","service","monarch","title","home","grievance","gratitude","rel","Rel","who","Who","want","he","him","his","hers","himself","He","Him","His","Hers","Himself"}
# the "office" condition (docs/CONTENT_GUIDE.md): the kinds of holder, the offices of the Reach and the rungs of the ladder
OFFICES={"sovereign","head","consul","magistrate","office","commander","admiral","treasurer","speaker","consul_senior","consul_junior","quaestor","aedile","praetor"}
# §4b: engine-written projections of the player's house — gate on them, but never adjustCounter them.
READONLY_COUNTERS={"title_rank","house_legitimacy","title_instability"}

# === §8 LOCKED CONTROLLED VOCABULARIES (the canonical lists — see docs/PRAETORIA_VOCAB.md) ===
# the houses every start is laid over (content/galaxy/the_reach_houses.json): a start's own people may be sworn to one of them
import re as _re
BASELINE_HOUSES={h["id"] for h in json.loads(_re.sub(r"(?m)^\s*//.*$","",open("content/galaxy/the_reach_houses.json",encoding="utf-8").read()))["houses"]}
NATURE={"Ambitious","Arrogant","Cruel","Honorable","Just","Loyal","Proud","Ruthless","Vengeful"}
APTITUDE={"Administrator","Brilliant","Diplomat","Duelist","Greedy","Orator","Paranoid","Quartermaster","Schemer","Strategist","Tactician"}
SKILLS={"administration","charisma","diplomacy","discipline","economics","engineering","gunnery","intrigue","law","leadership","logistics","oratory","tactics"}
AMBITIONS={"amass_a_fortune","command_a_fleet","earn_a_command","master_the_senate","outshine_all_rivals","restore_house_fortunes","seize_the_throne","win_a_great_love"}
# the later ambitions (content/traits/traits.json, "later"): offered to a head whose first is won, never drawn for a relative; a start's own
# protagonist may open on one, where the first would be won before the game begins (the Old Lion, round 4)
LATER_AMBITIONS={"hold_the_consulship","make_the_house_first","an_act_that_stands","win_a_battle_in_command","command_the_reach","hold_three_worlds","double_the_fortune","raise_an_heir","hold_six_worlds","win_a_war"}
TRACKS={"military","stewardship","law"}
# pre-existing catalog ids the guide ships (a bundle of NEW content must not redefine them; in
# split mode they are loaded as part of the corpus, so the guard is bundle-only — see validate_holdings)
EXIST_SPECS={"agri_world","forge_world","trade_hub","fortress","research_station"}
EXIST_BUILDS={"power_plant","mine","farm_complex","market"}

# True when validating a single merged bundle (arg given); False when scanning ./content/.
BUNDLE = len(sys.argv) > 1

errors=[]; warns=[]

def _read_jsonc(path):
    """Parse JSON that may carry // and /* */ comments and trailing commas (string-aware, so a
    "//" used as an object KEY or inside a value is preserved)."""
    s=open(path,encoding="utf-8").read()
    out=[]; i=0; n=len(s); instr=False; esc=False
    while i<n:
        c=s[i]
        if instr:
            out.append(c)
            if esc: esc=False
            elif c=="\\": esc=True
            elif c=='"': instr=False
            i+=1; continue
        if c=='"': instr=True; out.append(c); i+=1; continue
        if c=="/" and i+1<n and s[i+1]=="/":
            while i<n and s[i]!="\n": i+=1
            continue
        if c=="/" and i+1<n and s[i+1]=="*":
            i+=2
            while i+1<n and not (s[i]=="*" and s[i+1]=="/"): i+=1
            i+=2; continue
        out.append(c); i+=1
    t="".join(out)
    t=re.sub(r",(\s*[}\]])", r"\1", t)   # drop trailing commas
    return json.loads(t)

def load_corpus():
    """Returns (events, texts{by id}, specs[], builds[], scenarios[])."""
    if BUNDLE:
        b=_read_jsonc(sys.argv[1]).get("praetoria_content_bundle",{})
        return (b.get("events",[]), {t["id"]:t for t in b.get("texts",[])},
                b.get("specializations",[]), b.get("buildings",[]), b.get("scenarios",[]))
    ev=[]; tx={}; sp=[]; bd=[]; sc=[]
    for f in glob.glob("content/events/*.json"): ev+=_read_jsonc(f).get("events",[])
    for f in glob.glob("content/text/*.json"):
        for t in _read_jsonc(f).get("texts",[]): tx[t["id"]]=t
    for f in glob.glob("content/holdings/*.json"):
        d=_read_jsonc(f); sp+=d.get("specializations",[]); bd+=d.get("buildings",[])
    for f in glob.glob("content/scenarios/*.json"): sc.append(_read_jsonc(f))
    return ev,tx,sp,bd,sc

def walk(conds,ctx,roles):
    for c in conds:
        if c.get("type")=="deed": continue
        if c.get("type") not in COND: errors.append(f"[{ctx}] bad condition '{c.get('type')}'")
        if c.get("type")=="trait":
            tr=c.get("trait"); kind=c.get("kind","any")
            if kind=="nature" and tr not in NATURE: errors.append(f"[{ctx}] unlocked nature trait '{tr}'")
            if kind=="aptitude" and tr not in APTITUDE: errors.append(f"[{ctx}] unlocked aptitude trait '{tr}'")
            if kind=="any" and tr not in NATURE|APTITUDE: errors.append(f"[{ctx}] unknown trait '{tr}'")
        if c.get("type")=="skill" and c.get("skill") not in SKILLS:
            errors.append(f"[{ctx}] unlocked skill '{c.get('skill')}'")
        if c.get("type")=="era" and c.get("era") not in ERAS:
            errors.append(f"[{ctx}] bad era '{c.get('era')}'")
        if c.get("type")=="track" and c.get("track") not in TRACKS:
            errors.append(f"[{ctx}] unlocked track '{c.get('track')}'")
        if c.get("type")=="sphere" and c.get("sphere") not in SPHERES:
            errors.append(f"[{ctx}] bad sphere '{c.get('sphere')}'")
        if c.get("type") in ("title","claim") and c.get("title") not in TITLES:
            errors.append(f"[{ctx}] bad title id '{c.get('title')}'")
        if c.get("type")=="office" and c.get("office") not in OFFICES:
            errors.append(f"[{ctx}] unknown office '{c.get('office')}'")
        if "of" in c:
            v=c["of"]; walk(v if isinstance(v,list) else [v],ctx,roles)
        for rf in ("role","from","to"):
            if rf in c and c[rf] not in roles: errors.append(f"[{ctx}] unbound role '{c[rf]}'")
        if "vsRole" in c and c["vsRole"] not in roles: errors.append(f"[{ctx}] unbound vsRole '{c['vsRole']}'")

def check_tokens(text,roles,ctx):
    for role,field in re.findall(r"\{(\w+)\.(\w+)\}",text):
        if role not in roles: errors.append(f"[{ctx}] token role '{role}' undeclared")
        if field not in TOKEN_FIELDS: errors.append(f"[{ctx}] token bad field '{field}'")
    # {era:Republic wording|Imperium wording} — exactly two plain alternatives, no nested tokens (docs/TITLES.md)
    for body in re.findall(r"\{era:([^}]*)\}",text):
        if body.count("|")!=1 or "{" in body: errors.append(f"[{ctx}] malformed era token '{{era:{body}}}' (want {{era:A|B}}, no nesting)")
    if re.search(r"\{era:[^}]*$",text): errors.append(f"[{ctx}] unclosed era token")
    # {years:counter}: a world counter said as years in words; the counter is one plain key
    for body in re.findall(r"\{years:([^}]*)\}",text):
        if not re.fullmatch(r"[a-z0-9_]+",body): errors.append(f"[{ctx}] malformed years token '{{years:{body}}}' (want {{years:counter_key}})")
    # {terms:custom|short|wide}: the emergency powers as granted (TextRenderer); exactly three plain alternatives
    for body in re.findall(r"\{terms:([^}]*)\}",text):
        if body.count("|")!=2 or "{" in body: errors.append(f"[{ctx}] malformed terms token '{{terms:{body}}}' (want {{terms:A|B|C}}, no nesting)")
    for bare in re.findall(r"\{(\w+)\}",text):
        errors.append(f"[{ctx}] malformed token '{{{bare}}}' (missing .field)")

def validate_events(ev,tx):
    ids=set(); written=set(); read=set()
    for e in ev:
        eid=e["id"]
        if eid in ids: errors.append(f"DUPLICATE event id '{eid}'")
        ids.add(eid)
        if e.get("tier","situation") not in TIERS: errors.append(f"[{eid}] bad tier")
        if "scene" in e and not os.path.exists(os.path.join(os.path.dirname(os.path.abspath(__file__)),"src","Web","wwwroot","img","scenes",f"{e['scene']}.webp")):
            errors.append(f"[{eid}] scene '{e['scene']}' is not a painting in src/Web/wwwroot/img/scenes")
        roles={"self"}
        for r in e.get("roles",[]):
            roles.add(r["name"]); walk(r.get("when",[]),f"{eid}/role:{r['name']}",roles)
        walk(e.get("when",[]),f"{eid}/when",roles)
        for a in e.get("ambitions",[]):
            if a not in AMBITIONS: errors.append(f"[{eid}] unlocked ambition tag '{a}'")
        if eid not in tx: errors.append(f"[{eid}] NO TEXT RECORD"); continue
        t=tx[eid]
        if not t.get("title") or not t.get("body"): errors.append(f"[{eid}] missing title/body")
        check_tokens(json.dumps(t),roles,eid)
        cids=set()
        for ch in e.get("choices",[]):
            cid=ch["id"]; cids.add(cid)
            if cid not in t.get("choices",{}): errors.append(f"[{eid}/{cid}] NO CHOICE TEXT")
            for k in ch.get("cost",{}):
                if k not in POOLS: errors.append(f"[{eid}/{cid}] bad pool '{k}'")
            walk(ch.get("requires",[]),f"{eid}/{cid}/req",roles)
            for ef in ch.get("effects",[]):
                if ef["type"] not in EFF: errors.append(f"[{eid}/{cid}] bad effect '{ef['type']}'")
                for rf in ("role","from","to"):
                    if rf in ef and ef[rf] not in roles: errors.append(f"[{eid}/{cid}] effect unbound role '{ef[rf]}'")
                # "coin" is single credits (docs/MONEY.md): a scene may pay or take them, but nothing is sold for them and no building costs them
                if ef["type"] in ("adjustResource","sellAtMarket") and ef.get("resource") not in RES and not (ef["type"] == "adjustResource" and ef.get("resource") == "coin"): errors.append(f"[{eid}/{cid}] bad resource")
                if ef["type"]=="addTrait":
                    tr=ef.get("trait"); kind=ef.get("kind","aptitude")
                    pool=NATURE if kind=="nature" else APTITUDE
                    if tr not in pool: errors.append(f"[{eid}/{cid}] addTrait unlocked {kind} '{tr}'")
                if ef["type"]=="adjustSkill" and ef.get("skill") not in SKILLS:
                    errors.append(f"[{eid}/{cid}] adjustSkill unlocked skill '{ef.get('skill')}'")
                if ef["type"] in ("grantClaim","revokeClaim","setTitle") and ef.get("title") not in TITLES:
                    errors.append(f"[{eid}/{cid}] {ef['type']} bad title id '{ef.get('title')}'")
                if ef["type"]=="addBond" and ef.get("bond") not in BONDS:
                    errors.append(f"[{eid}/{cid}] addBond bad bond '{ef.get('bond')}'")
                if ef["type"]=="adjustCounter" and ef.get("key") in READONLY_COUNTERS:
                    errors.append(f"[{eid}/{cid}] adjustCounter on READ-ONLY counter '{ef.get('key')}' "
                                  f"(engine-written; use setTitle/adjustLegitimacy/grantClaim)")
                if ef["type"]=="log": check_tokens(ef.get("text",""),roles,f"{eid}/{cid}/log")
                if ef["type"] in ("setCharFlag","setWorldFlag"): written.add(ef["flag"])
                if "//" in ef: errors.append(f"[{eid}/{cid}] stray '//' key inside effect")
        if e.get("choices") and all(ch.get("requires") for ch in e["choices"]):
            errors.append(f"[{eid}] every choice is gated by `requires` — leave one ungated or the event can be un-actionable and is re-offered every turn")
        # never fewer than two answers open (docs/EVENTS.md, "Two answers open"): a card is drawn only when two of its answers are open
        if len(e.get("choices",[]))==1: errors.append(f"[{eid}] one answer only: give it a second, or it can only ever be shown with one answer open")
        # a waiting time is whole years, 0 or more (docs/EVENTS.md, "Waiting times")
        if "cooldown" in e and (not isinstance(e["cooldown"],int) or isinstance(e["cooldown"],bool) or e["cooldown"]<0): errors.append(f"[{eid}] cooldown must be a whole number of years, 0 or more")
        orphan=set(t.get("choices",{}))-cids
        if orphan: errors.append(f"[{eid}] orphan choice text {orphan}")
        # what somebody says to each answer (docs/EVENTS.md, "They answer"): only the event's own choices, and only its own roles
        rnames=[r["name"] for r in e.get("roles",[])]
        for src in [t]+t.get("versions",[]):
            for cid,r in src.get("replies",{}).items():
                r=r if isinstance(r,dict) else {"says":r}
                if cid not in cids: errors.append(f"[{eid}] reply to unknown choice '{cid}'")
                if r.get("by") and r["by"]!="none" and r["by"] not in rnames: errors.append(f"[{eid}] reply by unknown role '{r['by']}'")
                if not r.get("says","").strip(): errors.append(f"[{eid}] empty reply to '{cid}'")
                if r.get("mood","") not in ("","calm","warm","proud","stern"): errors.append(f"[{eid}] reply to '{cid}': unknown mood '{r['mood']}'")
                check_tokens(r.get("says",""),roles,f"{eid}/{cid}/reply")
        # the other versions of the words (docs/EVENTS.md, "Versions"): a body each, and only the event's own choices
        for vi,ver in enumerate(t.get("versions",[]),start=2):
            if not ver.get("body"): errors.append(f"[{eid}] version {vi} has no body")
            if ver.get("if") and not ver["if"].startswith("landless:"): read.add(ver["if"])   # a scene that remembers an answer
            vorph=set(ver.get("choices",{}))-cids
            if vorph: errors.append(f"[{eid}] version {vi} names choices the event does not have: {vorph}")
        def collect(conds):
            for c in conds:
                if c.get("type") in ("charFlag","worldFlag"): read.add(c["flag"])
                if "of" in c: collect(c["of"] if isinstance(c["of"],list) else [c["of"]])
        collect(e.get("when",[]))
        for r in e.get("roles",[]): collect(r.get("when",[]))
    for tid in tx:
        if tid not in ids: errors.append(f"orphan text record '{tid}'")
    dead=read-written
    # engine-managed/scenario-seeded flags are legitimately read-only here:
    dead={f for f in dead if not f.startswith("evt:")}
    if dead: warns.append(f"flags read but never written in events (ok if scenario-seeded or engine-set): {sorted(dead)}")
    unread=written-read
    if unread: warns.append(f"flags written but never read by any event (dead-end chains; fine for markers/future hooks): {sorted(unread)}")
    return ids

def validate_holdings(sp,bd):
    specs={}; builds={}
    for s in sp:
        # In split mode the base catalog is part of the corpus; only flag a TRUE duplicate.
        if s["id"] in specs or (BUNDLE and s["id"] in EXIST_SPECS): errors.append(f"dup spec id '{s['id']}'")
        specs[s["id"]]=s
        for grp in ("yield","upkeep"):
            for k in s.get(grp,{}):
                if k not in RES: errors.append(f"spec {s['id']}.{grp} bad resource '{k}'")
    for b in bd:
        if b["id"] in builds or (BUNDLE and b["id"] in EXIST_BUILDS): errors.append(f"dup building id '{b['id']}'")
        builds[b["id"]]=b
        for grp in ("cost","yield","upkeep"):
            for k in b.get(grp,{}):
                if k not in RES: errors.append(f"building {b['id']}.{grp} bad resource '{k}'")
    allspecs=set(specs)|EXIST_SPECS
    for bid,b in builds.items():
        if "requires" in b and b["requires"] not in allspecs:
            errors.append(f"building {bid} requires unknown spec '{b['requires']}'")
    return specs,builds

HOLDING_KINDS={"planet","station","claim"}
PLANET_CLASSES={"terran","arid","ocean","forge","frozen","gas","belt","barren"}

def _load_galaxies():
    """Galaxies (systems + regions + lanes) and the minor-house baselines that share the directory."""
    gal={}
    for f in glob.glob("content/galaxy/*.json"):
        g=_read_jsonc(f)
        if "systems" not in g: continue          # a baseline (minor houses) file — validated with the scenarios
        ids={s["id"] for s in g.get("systems",[])}
        regions={r["id"] for r in g.get("regions",[])}
        for r in g.get("regions",[]):
            if r.get("ring","middle") not in {"core","middle","rim","beyond"}: errors.append(f"galaxy {g.get('id')} region {r['id']} unknown ring '{r.get('ring')}'")
        if g.get("capital") and g["capital"] not in ids: errors.append(f"galaxy {g.get('id')} capital '{g['capital']}' is not a system")
        for ring,rules in (g.get("rings") or {}).items():
            if ring=="//": continue
            if ring not in {"core","middle","rim","beyond"}: errors.append(f"galaxy {g.get('id')} rings: unknown ring '{ring}'")
            for k in rules:
                if k not in {"prosperity","unrestDrift","lawlessnessDrift","lawlessnessStart","allegiance","tradeBonus","charterBonus","//"}: errors.append(f"galaxy {g.get('id')} rings.{ring}: unknown rule '{k}'")
        if g.get("systems") and not g.get("capital"): warns.append(f"galaxy {g.get('id')} names no capital")
        for s in g.get("systems",[]):
            if s.get("region") and s["region"] not in regions: errors.append(f"galaxy {g.get('id')} system {s['id']} in unknown region '{s['region']}'")
            if s.get("planet","terran") not in PLANET_CLASSES: errors.append(f"galaxy {g.get('id')} system {s['id']} unknown planet class '{s.get('planet')}'")
            if not isinstance(s.get("belt",0),int) or not 0 <= s.get("belt",0) <= 5: errors.append(f"galaxy {g.get('id')} system {s['id']} belt must be 0..5")
            bodies=s.get("bodies",[])
            if bodies:
                prim=[b for b in bodies if b.get("primary")]
                if len(prim)!=1: errors.append(f"galaxy {g.get('id')} system {s['id']} needs exactly one primary body")
                elif prim[0].get("class")!=s.get("planet","terran"): errors.append(f"galaxy {g.get('id')} system {s['id']} primary body class differs from the system's planet")
                for b in bodies:
                    if b.get("class","barren") not in PLANET_CLASSES: errors.append(f"galaxy {g.get('id')} system {s['id']} body {b.get('name')} unknown class '{b.get('class')}'")
            else: warns.append(f"galaxy {g.get('id')} system {s['id']} lists no bodies")
        deg={i:0 for i in ids}
        for a,b in g.get("lanes",[]):
            if a in deg: deg[a]+=1
            if b in deg: deg[b]+=1
        if ids and max(deg.values())>5: warns.append(f"galaxy {g.get('id')}: a system has more than five lanes; the web is meant to be sparse")
        if ids and min(deg.values())<1: errors.append(f"galaxy {g.get('id')}: a system has no lane")
        for r in regions:
            if not any(s.get("region")==r for s in g.get("systems",[])): errors.append(f"galaxy {g.get('id')} region {r} has no systems")
        for a,b in g.get("lanes",[]):
            if a not in ids or b not in ids: errors.append(f"galaxy {g.get('id')} lane {a}-{b} references an unknown system")
        if g.get("baseline") and not os.path.exists(f"content/galaxy/{g['baseline']}.json"): errors.append(f"galaxy {g.get('id')} names missing baseline '{g['baseline']}'")
        gal[g["id"]]=ids
    return gal

def _baselines():
    out=[]
    for f in glob.glob("content/galaxy/*.json"):
        g=_read_jsonc(f)
        if "systems" in g: continue
        g.setdefault("protagonist", None); g.setdefault("era","fractured_stars"); g["galaxy"]=None; g["_baseline"]=True
        out.append(g)
    return out

def validate_creation():
    """traits.json must BE the locked lists; backgrounds may only use locked vocabulary."""
    for f in glob.glob("content/traits/*.json"):
        t=_read_jsonc(f)
        for key,locked in (("nature",NATURE),("aptitude",APTITUDE),("ambitions",AMBITIONS)):
            if key not in t: continue
            ids={x["id"] for x in t.get(key,[])}
            if ids!=locked:
                errors.append(f"{f} '{key}' differs from the locked vocabulary: missing {sorted(locked-ids)}, extra {sorted(ids-locked)}")
        for act,row in t.get("friction",{}).items():
            for tr in row:
                if tr not in NATURE|APTITUDE: errors.append(f"friction '{act}': unlocked trait '{tr}'")
    for f in glob.glob("content/honors/*.json"):
        for h in _read_jsonc(f).get("honors",[]):
            walk(h.get("when",[]),f"honor:{h.get('id')}",{"self"})
            for ef in h.get("effects",[]):
                if ef.get("type") not in EFF: errors.append(f"honor {h.get('id')}: bad effect '{ef.get('type')}'")
    for f in glob.glob("content/great_crisis/*.json"):
        g=_read_jsonc(f).get("greatCrisis",{})
        for st in g.get("stages",[]):
            for ef in st.get("effects",[]):
                if ef.get("type") not in EFF: errors.append(f"great crisis stage {st.get('id')}: bad effect '{ef.get('type')}'")
            if st.get("behavior","") not in ("","blocs","bloc_war","climax","resolution"): errors.append(f"great crisis stage {st.get('id')}: unknown behavior")
    ship_ids=set()
    for f in glob.glob("content/fleets/*.json"):
        d=_read_jsonc(f)
        for c in d.get("classes",[]):
            ship_ids.add(c.get("id"))
            for grp in ("cost","upkeep"):
                for k in c.get(grp,{}):
                    if k not in RES: errors.append(f"ship class {c.get('id')}.{grp} bad resource '{k}'")
    # the free companies (docs/MILITARY.md, "Free companies"): classes, harbours, tempers, prices
    system_ids=set()
    for f in glob.glob("content/galaxy/*.json"):
        for s in _read_jsonc(f).get("systems",[]): system_ids.add(s.get("id"))
    for f in glob.glob("content/fleets/*.json"):
        seen_co=set()
        for c in _read_jsonc(f).get("companies",[]):
            cid=c.get("id","?")
            if cid in seen_co: errors.append(f"free company {cid}: duplicate id")
            seen_co.add(cid)
            for k,n in c.get("ships",{}).items():
                if k not in ship_ids: errors.append(f"free company {cid}: unknown ship class '{k}'")
                if not isinstance(n,int) or n<=0: errors.append(f"free company {cid}: {k} must be a whole number above nought")
            if sum(c.get("ships",{}).values())<2: errors.append(f"free company {cid}: two hulls or more")
            if c.get("temper") not in ("steady","greedy","fickle"): errors.append(f"free company {cid}: temper is steady, greedy or fickle")
            if not isinstance(c.get("price"),int) or c.get("price")<=0: errors.append(f"free company {cid}: a price above nothing")
            if c.get("harbour") not in system_ids: errors.append(f"free company {cid}: no system '{c.get('harbour')}' for its harbour")
            cap=c.get("captain",{})
            if not cap.get("name"): errors.append(f"free company {cid}: no captain")
            if cap.get("sex") not in ("female","male"): errors.append(f"free company {cid}: the captain's sex is female or male")
    for f in glob.glob("content/backgrounds/*.json"):
        for b in _read_jsonc(f).get("backgrounds",[]):
            bid=b.get("id","?")
            for t in b.get("nature",[]):
                if t not in NATURE: errors.append(f"background {bid}: unlocked nature '{t}'")
            for t in b.get("aptitude",[]):
                if t not in APTITUDE: errors.append(f"background {bid}: unlocked aptitude '{t}'")
            for s in b.get("skills",{}):
                if s not in SKILLS: errors.append(f"background {bid}: unlocked skill '{s}'")
            for k in b.get("treasury",{}):
                if k not in RES: errors.append(f"background {bid}: bad treasury key '{k}'")
            if b.get("trackHint") and b["trackHint"] not in TRACKS: errors.append(f"background {bid}: unlocked trackHint")
            if b.get("ambitionHint") and b["ambitionHint"] not in AMBITIONS: errors.append(f"background {bid}: unlocked ambitionHint")

def validate_scenarios(sc,allspecs):
    vocab={"nature":set(),"aptitude":set(),"skills":set(),"ambition":set(),"track":set()}
    galaxies=_load_galaxies() if not BUNDLE else {}
    for d in sc:
        sid=d.get("id","?")
        gid=d.get("galaxy")
        if gid and not BUNDLE:
            if gid not in galaxies: errors.append(f"[{sid}] unknown galaxy '{gid}'")
            else:
                for h in d.get("holdings",[]):
                    if h.get("system") and h["system"] not in galaxies[gid]: errors.append(f"[{sid}] holding {h['id']} in unknown system '{h['system']}'")
                for f in d.get("fleets",[]):
                    if f.get("system") not in galaxies[gid]: errors.append(f"[{sid}] fleet {f.get('id')} in unknown system '{f.get('system')}'")
                    if f.get("owner") not in {h["id"] for h in d.get("houses",[])}: errors.append(f"[{sid}] fleet {f.get('id')} has unknown owner '{f.get('owner')}'")
                for b in d.get("businesses",[]):
                    if b.get("system") not in galaxies[gid]: errors.append(f"[{sid}] venture {b.get('id')} in unknown system '{b.get('system')}'")
                    if b.get("owner") not in {h["id"] for h in d.get("houses",[])}: errors.append(f"[{sid}] venture {b.get('id')} owned by unknown house '{b.get('owner')}'")
        chars={c["id"] for c in d.get("characters",[])}
        # a scenario laid over a galaxy also has that galaxy's standing houses and their people (the baseline the loader merges in)
        if gid and not BUNDLE:
            try:
                base=json.load(open(os.path.join("content","galaxy",gid+"_houses.json")))
                chars |= {c["id"] for c in base.get("characters",[])}
            except Exception: pass
        houses={h["id"] for h in d.get("houses",[])}
        for h in d.get("holdings",[]):
            if h.get("kind","planet") not in HOLDING_KINDS: errors.append(f"[{sid}] holding {h['id']} unknown kind '{h.get('kind')}'")
            if h.get("governor") and h["governor"] not in chars: errors.append(f"[{sid}] holding {h['id']} governor '{h['governor']}' is not a character")
            if h.get("governor") and next((c for c in d.get("characters",[]) if c["id"]==h["governor"]),{}).get("house")!=h.get("owner"): errors.append(f"[{sid}] holding {h['id']} governor is not of the owning house")
            if h.get("owner") not in houses: errors.append(f"[{sid}] holding {h['id']} unknown owner '{h.get('owner')}'")
        if d.get("_baseline"):
            seen={}
            for h in d.get("holdings",[]):
                if h.get("kind","planet")=="planet": 
                    if h["system"] in seen: errors.append(f"[{sid}] two baseline planets in system {h['system']}")
                    seen[h["system"]]=h["id"]
        if not d.get("_baseline") and d.get("protagonist") not in chars: errors.append(f"[{sid}] protagonist not in characters")
        if d.get("era") not in ERAS: errors.append(f"[{sid}] bad era '{d.get('era')}'")
        for h in d.get("houses",[]):
            for k in h.get("treasury",{}):
                if k not in RES: errors.append(f"[{sid}] house {h['id']} bad treasury key '{k}'")
        for c in d.get("characters",[]):
            if c["house"] not in houses and c["house"] not in BASELINE_HOUSES: errors.append(f"[{sid}] char {c['id']} unknown house")
            if c.get("careerTrack") not in TRACKS: errors.append(f"[{sid}] char {c['id']} unlocked track '{c.get('careerTrack')}'")
            amb=c.get("ambition")
            if (amb or c.get("age",18)>=16) and amb not in AMBITIONS and not (c["id"]==d.get("protagonist") and amb in LATER_AMBITIONS): errors.append(f"[{sid}] char {c['id']} unlocked ambition '{amb}'")   # children choose at sixteen
            vocab["track"].add(c.get("careerTrack")); vocab["ambition"].add(c.get("ambition"))
            for t in c.get("nature",[]):
                if t not in NATURE: errors.append(f"[{sid}] char {c['id']} unlocked nature '{t}'")
                vocab["nature"].add(t)
            for t in c.get("aptitude",[]):
                if t not in APTITUDE: errors.append(f"[{sid}] char {c['id']} unlocked aptitude '{t}'")
                vocab["aptitude"].add(t)
            for sk in c.get("skills",{}):
                if sk not in SKILLS: errors.append(f"[{sid}] char {c['id']} unlocked skill '{sk}'")
                vocab["skills"].add(sk)
        for r in d.get("relationships",[]):
            for end in ("from","to"):
                if r[end] not in chars: errors.append(f"[{sid}] relationship {end} not a character")
            if r.get("bond","none") not in BONDS: errors.append(f"[{sid}] bad bond '{r.get('bond')}'")
            if not (-100<=r.get("disposition",0)<=100): errors.append(f"[{sid}] disposition out of range")
        for h in d.get("holdings",[]):
            if h["owner"] not in houses: errors.append(f"[{sid}] holding unknown owner")
            if h["specialization"] not in allspecs: errors.append(f"[{sid}] holding unknown spec '{h['specialization']}'")
    return vocab

def validate_businesses(allspecs):
    """content/businesses: ids, resource keys, requirement targets, finance rules."""
    n=0
    for f in glob.glob("content/businesses/*.json"):
        d=_read_jsonc(f); seen=set()
        for b in d.get("businesses",[]):
            n+=1
            if b["id"] in seen: errors.append(f"dup business id '{b['id']}'")
            seen.add(b["id"])
            for grp in ("cost","yield","flat","upkeep","expandCost"):
                for k in b.get(grp,{}):
                    if k not in RES: errors.append(f"business {b['id']}.{grp} bad resource '{k}'")
            if not b.get("yield") and not b.get("flat"): warns.append(f"business {b['id']} yields nothing")
            req=b.get("requires",{})
            for sp_ in req.get("specializations",[]):
                if sp_ not in allspecs: errors.append(f"business {b['id']} requires unknown spec '{sp_}'")
            for pc in req.get("planetClasses",[]):
                if pc not in PLANET_CLASSES: errors.append(f"business {b['id']} requires unknown planet class '{pc}'")
            if b.get("maxLevel",3)<1: errors.append(f"business {b['id']} maxLevel < 1")
        fin=d.get("finance",{})
        if fin and fin.get("loanRepay",26)<=fin.get("loanPrincipal",20): errors.append("finance: loanRepay must exceed loanPrincipal")
    return n

def validate_no_em_dash():
    """The owner's style: no em dashes in anything a player reads (docs/VISUAL_SYSTEM.md, rule 9). Every string of the content is read."""
    if BUNDLE: return
    root=os.path.join(os.path.dirname(os.path.abspath(__file__)),"content")
    for dp,_,fs in os.walk(root):
        for f in fs:
            if not f.endswith(".json"): continue
            p=os.path.join(dp,f)
            with open(p,encoding="utf-8") as fh:
                for i,line in enumerate(fh,1):
                    if "\u2014" in line: errors.append(f"{os.path.relpath(p,root)}:{i} has an em dash: use a comma, colon or full stop")

# A number in a start's own words against the start's data (docs/STEAM_REVIEW.md, item 8: the Academy's card said 17 and its words
# sixteen). A start's "//" says "You are <name>, <age in words>, ..." and its first steps may say "You are <age in words>.": each must be
# the protagonist's age as the file gives it. (That an Academy start's file gives the age the Academy enters a cadet at is a C# test,
# FactsTests, which reads the engine's own figure.)
_ONES={w:i for i,w in enumerate("nought one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".split())}
_TENS={w:i*10 for i,w in enumerate("_ _ twenty thirty forty fifty sixty seventy eighty ninety".split()) if i>=2}
def _number_word(s):
    s=s.strip().lower()
    if s in _ONES: return _ONES[s]
    if s in _TENS: return _TENS[s]
    if "-" in s:
        a,b=s.split("-",1)
        if a in _TENS and b in _ONES and 0<_ONES[b]<10: return _TENS[a]+_ONES[b]
    return None

def validate_start_ages(sc):
    if BUNDLE: return
    fy="content/academy/first_years.json"
    steps=_read_jsonc(fy).get("starts",{}) if os.path.exists(fy) else {}
    for d in sc:
        sid=d.get("id","?"); p=next((c for c in d.get("characters",[]) if c.get("id")==d.get("protagonist")),None)
        if not p: continue
        age=p.get("age"); said=d.get("//","")
        for m in re.finditer(r"You are ([^,.]+), ([a-z]+(?:-[a-z]+)?)[,.]", said if isinstance(said,str) else ""):
            n=_number_word(m.group(2))
            if n is not None and n!=age: errors.append(f"[{sid}] says the protagonist is {m.group(2)} ({n}), but the file gives the age {age}")
        for st in steps.get(sid,[]):
            for m in re.finditer(r"\bYou are ([a-z]+(?:-[a-z]+)?)[.,]", st.get("text","")):
                n=_number_word(m.group(1))
                if n is not None and n!=age: errors.append(f"[{sid}] first step '{st.get('id')}' says you are {m.group(1)} ({n}), but the protagonist is {age}")

# The tutorial (docs/TUTORIAL.md; content/tutorial/tutorial.json): played from a start that exists, its raiders set in a system of the map
# a lane from the house's fleet, its motion of a kind the Senate knows moved by a house of the start, its mentor's report an event; every
# step with an id of its own, a part of the tutorial's, the mentor's words, a thing to do and an end the engine reads, and only the names
# the coach knows in its words; no en dash either (the em dash is read for every file above).
TUTORIAL_ACTS={"vote","fleet","buy","venture","build","law","battle","whip","heir","save","report","post","dealing","defended"}
TUTORIAL_PLACES={"map","fleet","odds","brief","character","dynasty","house","planets","military","exchange","senate","laws","houses","chronicle","office","key"}
TUTORIAL_TOKENS={"house","rank","first","seat","seatAt","seatAtId","fleet","fleetAt","fleetAtId","fleetId","raiders","raidersAt","raidersAtId","heir","heirFirst","heir.he","heir.him","heir.his","motion","motionBy","motionId","mentor","year","gate","gateId","gateBy","rival","rivalFirst","rivalHouse","kin","kinFirst","threat","threatId","threatBy","lawHeir","lawHeirFirst","lawHeir.him","struck","years","Years"}
def validate_tutorial(ev,sc):
    if BUNDLE: return
    p="content/tutorial/tutorial.json"
    if not os.path.exists(p): return
    t=_read_jsonc(p); where="tutorial"
    start=next((d for d in sc if d.get("id")==t.get("start")),None)
    if not start: errors.append(f"[{where}] start '{t.get('start')}' is not a scenario"); return
    galaxy=_read_jsonc("content/galaxy/the_reach.json"); systems={x["id"] for x in galaxy.get("systems",[])}
    lanes=[tuple(l) for l in galaxy.get("lanes",[])]
    setup=t.get("setup",{}); at=setup.get("raidersAt","")
    if at not in systems: errors.append(f"[{where}] raiders are set at '{at}', which is not a system of the map")
    pid=start.get("protagonist"); house=next((c.get("house") for c in start.get("characters",[]) if c.get("id")==pid),None)
    fleets=[f for f in start.get("fleets",[]) if f.get("owner")==house]
    if not any((f.get("system"),at) in lanes or (at,f.get("system")) in lanes for f in fleets): errors.append(f"[{where}] the raiders at '{at}' are not a lane from a fleet of the house")
    mo=setup.get("motion",{}); kinds={m["id"] for m in (_read_jsonc("content/senate/motions.json").get("motions") or [])}
    if mo and mo.get("kind") not in kinds: errors.append(f"[{where}] the motion '{mo.get('kind')}' is not a kind the Senate knows")
    if mo and mo.get("by") not in {h.get("id") for h in start.get("houses",[])}: errors.append(f"[{where}] the motion is moved by '{mo.get('by')}', which is not a house of the start")
    if setup.get("opening") and setup["opening"] not in {e["id"] for e in ev}: errors.append(f"[{where}] the mentor's report '{setup['opening']}' is not an event")
    parts={x.get("id") for x in t.get("parts",[])}; ids=set()
    reports={r.get("event") for r in setup.get("reports",[])}|{setup.get("opening")}
    for r in setup.get("reports",[]):
        if r.get("event") not in {e["id"] for e in ev}: errors.append(f"[{where}] the report '{r.get('event')}' is not an event")
    if setup.get("rival") and setup["rival"] not in {h.get("id") for h in start.get("houses",[])}: errors.append(f"[{where}] the rival '{setup['rival']}' is not a house of the start")
    if setup.get("kin") and setup["kin"] not in {c.get("id") for c in start.get("characters",[]) if c.get("house")==house}: errors.append(f"[{where}] '{setup['kin']}' is not of the player's house")
    def words(sid,text):
        if "\u2013" in text: errors.append(f"[{where}/{sid}] has an en dash: use a comma, colon or full stop")
        for m in re.finditer(r"\{([a-zA-Z.]+)\}",text):
            if m.group(1) not in TUTORIAL_TOKENS: errors.append(f"[{where}/{sid}] the coach does not know the name {{{m.group(1)}}}")
    for st in t.get("steps",[]):
        sid=st.get("id","")
        if not sid or sid in ids: errors.append(f"[{where}] a step needs an id of its own ('{sid}')")
        ids.add(sid)
        if st.get("part") not in parts: errors.append(f"[{where}/{sid}] part '{st.get('part')}' is not among the parts")
        for k in ("title","say","do"):
            if not st.get(k): errors.append(f"[{where}/{sid}] has no {k}")
            words(sid,st.get(k,""))
        after=st.get("after",[]); lines=st.get("sayIf",[])+st.get("doIf",[])+([{"say":after}] if isinstance(after,str) else after)
        for l in lines: words(sid,l.get("say",""))
        for k in ("hint","show"): words(sid,st.get(k,""))
        for r in st.get("ring",[]): words(sid,r)
        for d in st.get("done","").split("|"):
            ok=(d=="next" and st.get("done")=="next") or d=="report" or (d.startswith("did:") and d[4:] in TUTORIAL_ACTS) \
               or (d.startswith("did:answered:") and d[13:] in reports) or (d.startswith("past:") and d[5:] in reports) \
               or (d.startswith("seen:") and d[5:].split(":")[0] in TUTORIAL_PLACES) or (d.startswith("year:") and d[5:].isdigit()) \
               or (d.startswith("poor:") and d[5:].split(":")[0] in TUTORIAL_PLACES)
            if not ok: errors.append(f"[{where}/{sid}] its end '{d}' is not one the engine reads")
        if st.get("in","") not in ("","event","brief","battle"): errors.append(f"[{where}/{sid}] is done in '{st.get('in')}', not event, brief or battle")
        if st.get("in") and not st.get("hint"): errors.append(f"[{where}/{sid}] is done in a box and has no hint for it")
    if not 30<=len(ids)<=45: errors.append(f"[{where}] has {len(ids)} steps: a tutorial of thirty to forty-five")
    su=t.get("summary",{})
    if not su.get("title") or not su.get("say") or not su.get("aims"): errors.append(f"[{where}] the closing card needs a title, words and aims")
    for a in [su.get("say","")]+[l.get("say","") for y in su.get("story",[]) for l in y.get("lines",[])]+su.get("aims",[])+[su.get("sign","")]: words("summary",a)

def validate_prologue():
    """How you came here (content/prologue.json): every start is a scenario, every face is in it or on the map, every painting is there, only the
    last scene asks, and every effect is one the game knows."""
    if BUNDLE: return
    root=os.path.dirname(os.path.abspath(__file__)); p=os.path.join(root,"content","prologue.json")
    if not os.path.exists(p): return
    galaxy=open(os.path.join(root,"content","galaxy","the_reach_houses.json"),encoding="utf-8").read(); seen=set()
    for o in json.load(open(p,encoding="utf-8"))["openings"]:
        sid=o["start"]; f=os.path.join(root,"content","scenarios",sid+".json")
        if not os.path.exists(f): errors.append(f"[prologue] no scenario '{sid}'"); continue
        people=open(f,encoding="utf-8").read()+galaxy
        for n,s in enumerate(o["scenes"]):
            at=f"prologue {sid} {n+1}"; last=n==len(o["scenes"])-1
            if not os.path.exists(os.path.join(root,"src","Web","wwwroot","img","scenes",s["scene"]+".webp")): errors.append(f"[{at}] no painting '{s['scene']}'")
            if s.get("who") and f'"id": "{s["who"]}"' not in people: errors.append(f"[{at}] nobody is '{s['who']}'")
            words=len(s["text"].split())
            if not 60<=words<=125: errors.append(f"[{at}] {words} words: 60 to 125")
            roles={"self","who"} if s.get("who") else {"self"}; check_tokens(json.dumps(s),roles,at)
            if bool(s.get("choices"))!=last: errors.append(f"[{at}] the last scene asks, and only the last")
            for c in s.get("choices",[]):
                if c["id"] in seen: errors.append(f"[{at}] answer '{c['id']}' is used twice")
                seen.add(c["id"])
                if c["mood"] not in ("calm","warm","proud","stern"): errors.append(f"[{at}] unknown mood '{c['mood']}'")
                for ef in c["effects"]:
                    if ef["type"] not in EFF: errors.append(f"[{at}] unknown effect '{ef['type']}'")

def validate_ground():
    """content/ground/ground.json: the battles on the ground (docs/GROUND.md)"""
    if BUNDLE: return
    p=os.path.join(os.path.dirname(os.path.abspath(__file__)),"content","ground","ground.json")
    if not os.path.exists(p): return
    err=errors.append
    for b in json.loads(re.sub(r"^\s*//.*$","",open(p,encoding="utf-8").read(),flags=re.M))["battles"]:
        w=f"[ground {b.get('id')}]"
        if b.get('world') not in ('forge','farm','ice','city'): err(f"{w}: no such kind of world: {b.get('world')}")
        pl=b.get('places',[])
        if len(pl)<6 or len({x[0] for x in pl})!=len(pl) or any(len(x)!=3 for x in pl): err(f"{w}: name at least six parts of the field, [name, x, y], each its own")
        for s in ('attacker','defender'):
            for k,n in b[s]['companies']:
                if k not in ('line','assault','guns'): err(f"{w}: {n} is of no kind of company: {k}")
            v=b[s].get('voice') or {}
            if len(v.get('took',[]))<2 or len(v.get('lost',[]))<2 or not all(v.get(x) for x in ('low','won','fell','last')): err(f"{w}: {b[s].get('captain')} needs two lines for an enemy company broken (took), two for one of their own (lost), and one each for low, won, fell and last")

def validate_conquest():
    """content/conquest/*.json: the wars by themselves (docs/CONQUEST.md)"""
    if BUNDLE: return
    root=os.path.join(os.path.dirname(os.path.abspath(__file__)),"content","conquest")
    if not os.path.isdir(root): return
    err=errors.append; hulls=("battleship","carrier","cruiser","frigate","corvette"); kinds=("line","assault","guns")
    for fn in sorted(x for x in os.listdir(root) if x.endswith(".json")):
        d=json.loads(re.sub(r"^\s*//.*$","",open(os.path.join(root,fn),encoding="utf-8").read(),flags=re.M)); w=f"[conquest {d.get('id')}]"
        worlds={x["id"]:x for x in d["worlds"]}; people={x["id"]:x for x in d["people"]}
        if len(worlds)!=len(d["worlds"]) or len(people)!=len(d["people"]): err(f"{w}: an id is used twice")
        for a,b in d["lanes"]:
            if a not in worlds or b not in worlds: err(f"{w}: a lane between {a} and {b}, and one of them is no world")
        seen,todo=set(),[next(iter(worlds))]
        while todo:
            x=todo.pop()
            if x in seen: continue
            seen.add(x); todo+=[b if a==x else a for a,b in d["lanes"] if x in (a,b)]
        if seen!=set(worlds): err(f"{w}: no lane reaches {', '.join(sorted(set(worlds)-seen))}")
        if d.get("prize") and d["prize"] not in worlds: err(f"{w}: the prize is no world: {d['prize']}")
        if not d.get("prize") and not d.get("need"): err(f"{w}: with no prize it must say how many worlds win it (need)")
        for x in d["worlds"]:
            if x["ground"] not in ("forge","farm","ice","city"): err(f"{w}: {x['name']} has no such ground: {x['ground']}")
            if x["kind"] not in ("open","fort","seat"): err(f"{w}: {x['name']} is of no kind: {x['kind']}")
            if not x.get("line"): err(f"{w}: nothing is said of {x['name']}")
            if x["owner"]<0 and x["garrison"]: err(f"{w}: {x['name']} is nobody's, and has a garrison")
            if x.get("warden") and people.get(x["warden"],{}).get("side")!=x["owner"]: err(f"{w}: {x['name']} is kept by {x['warden']}, who is not of its side")
            if len(x["garrison"])>6 or any(k not in kinds for k,_ in x["garrison"]): err(f"{w}: the garrison of {x['name']} is too large, or has a company of no kind")
        names=[n for s in d["sides"] for f in s["fleets"] for _,n in f["ships"]+f["companies"]]+[n for s in d["sides"] for n in s["ships"]+s["companies"]]+[n for x in d["worlds"] for _,n in x["garrison"]]
        for n in sorted({n for n in names if names.count(n)>1}): err(f"{w}: two are called {n}")
        for i,s in enumerate(d["sides"]):
            if worlds.get(s["seat"],{}).get("owner")!=i or worlds[s["seat"]]["kind"]!="seat": err(f"{w}: {s['house']} does not hold its seat")
            if not all(s.get(k) for k in ("opening","aim","won","lost")): err(f"{w}: {s['house']} needs an opening, an aim, and an ending for each way it can go")
            for f in s["fleets"]:
                if worlds.get(f["at"],{}).get("owner")!=i: err(f"{w}: {f['name']} does not begin at a world of its own")
                for role in ("admiral","captain"):
                    p=people.get(f[role],{})
                    if p.get("side")!=i or p.get("role")!=role: err(f"{w}: {f['name']} has no such {role}: {f[role]}")
                if len(f["ships"])>8 or len(f["companies"])>6 or any(k not in hulls for k,_ in f["ships"]) or any(k not in kinds for k,_ in f["companies"]): err(f"{w}: {f['name']} is too large, or has a ship or a company of no kind")
        for p in d["people"]:
            v=p.get("voice") or {}
            if p["role"]=="captain" and (len(v.get("took",[]))<2 or len(v.get("lost",[]))<2 or not all(v.get(x) for x in ("low","won","fell","last"))): err(f"{w}: {p['name']} needs two lines for an enemy company broken, two for one lost, and low, won, fell and last")
            if p["role"]=="admiral" and not (p.get("won") and p.get("lost")): err(f"{w}: {p['name']} needs a word on what became of them, won and lost")

def validate_asks():
    """One small thing a year (content/asks.json): each kind has what it comes to, four ways of asking or more and three of thanks, and only the tokens the game fills."""
    if BUNDLE: return
    p=os.path.join(os.path.dirname(os.path.abspath(__file__)),"content","asks.json")
    if not os.path.exists(p): return
    d=json.loads(re.sub(r"^\s*//.*$","",open(p,encoding="utf-8").read(),flags=re.M))["asks"]
    for k,a in d.items():
        if len(a["says"])<4 or len(a["thanks"])<3: errors.append(f"[asks {k}] needs 4 ways of asking and 3 of thanks")
        for s in [a["do"]]+a["says"]+a["thanks"]:
            for t in re.findall(r"\{(\w+)\}",s):
                if t not in ("who","about","sum","post","Post"): errors.append(f"[asks {k}] unknown token '{t}'")

def main():
    ev,tx,sp,bd,sc=load_corpus()
    validate_no_em_dash()
    validate_start_ages(sc)
    validate_events(ev,tx)
    validate_tutorial(ev,sc)
    validate_prologue()
    validate_asks()
    validate_ground()
    validate_conquest()
    if not BUNDLE: validate_creation()
    specs,builds=validate_holdings(sp,bd)
    nbiz=validate_businesses(set(specs)|EXIST_SPECS) if not BUNDLE else 0
    vocab=validate_scenarios(sc + ([] if BUNDLE else _baselines()), set(specs)|EXIST_SPECS)

    mode="bundle" if BUNDLE else "./content"
    print(f"CORPUS ({mode}): {len(ev)} events, {len(tx)} texts, {len(sp)} specs, {len(bd)} buildings, {nbiz} ventures, {len(sc)} scenarios")
    # §17 dominance audit
    cov={max(s['yield'],key=s['yield'].get) for s in sp if s.get('yield')}
    print(f"§17 resource dominance (specs): {sorted(cov)}  | upkeep-sinks: {[s['id'] for s in sp if not s.get('yield')]}")
    print("\n§8 VOCAB USED (review against docs/PRAETORIA_VOCAB.md):")
    for k,v in vocab.items(): print(f"  {k}: {sorted(x for x in v if x)}")
    if warns:
        print("\nWARNINGS:")
        for w in warns: print("  ~",w)
    if errors:
        print(f"\n{len(errors)} ERROR(S):")
        for e in errors: print("  -",e)
        sys.exit(1)
    print("\n=== VALIDATION PASSED — 0 errors ===")

if __name__=="__main__": main()

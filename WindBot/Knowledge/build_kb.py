#!/usr/bin/env python3
"""Extract provisional effect profiles from official Lua scripts only. Never executes Lua."""
import argparse, hashlib, json, re, zipfile, os, tempfile
from collections import Counter
from pathlib import Path

CARD = re.compile(r'(?:^|[/\\])c(\d+)\.lua$', re.I)
LEX = re.compile(r'--\[(=*)\[.*?\]\1\]|--[^\r\n]*|\[(=*)\[.*?\]\2\]|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\'|[A-Za-z_]\w*|\d+|[^\s]', re.S)
CALL = re.compile(r'\b([A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\s*\(')
SET = re.compile(r'\b([A-Za-z_]\w*)\s*:\s*Set([A-Za-z_]\w*)\s*\(')
CREATE = re.compile(r'\b([A-Za-z_]\w*)\s*=\s*(?:Effect\.CreateEffect\s*\(|([A-Za-z_]\w*)\s*:\s*Clone\s*\()')
REGISTER = re.compile(r'\b(?:[A-Za-z_]\w*\s*:\s*RegisterEffect|Duel\.RegisterEffect)\s*\(\s*([A-Za-z_]\w*)\b')
FUNCTION = re.compile(r'\bfunction\s+([A-Za-z_]\w*(?:[.:][A-Za-z_]\w*)*)\s*\(')

def sha(raw):
    return hashlib.sha1(b'blob '+str(len(raw)).encode()+b'\0'+raw).hexdigest()

def mask(text):
    # Keep offsets/newlines intact, but prevent strings/comments from acting as Lua code.
    return LEX.sub(lambda m: re.sub(r'[^\r\n]', ' ', m[0]) if m[0].startswith(('--','"',"'",'[')) and len(m[0])>1 else m[0], text)

def functions(clean):
    tokens=list(re.finditer(r'\b(?:function|if|for|while|do|repeat|end|until)\b',clean))
    stack=[]; found={}; incomplete=False
    for t in tokens:
        word=t[0]
        if word in ('function','if','for','while','repeat'):
            name=None
            if word=='function':
                m=FUNCTION.match(clean,t.start()); name=m[1] if m else None
            stack.append([word,t.start(),name,word in ('for','while')])
        elif word=='do':
            if stack and stack[-1][3]: stack[-1][3]=False
            else: stack.append(['do',t.start(),None,False])
        elif word=='end':
            if not stack or stack[-1][0]=='repeat': incomplete=True; continue
            kind,start,name,_=stack.pop()
            if kind=='function' and name: found[name]=clean[start:t.end()]
        elif word=='until':
            if stack and stack[-1][0]=='repeat': stack.pop()
            else: incomplete=True
    return found,incomplete or bool(stack)

def args(text,start):
    depth=1
    for i in range(start,len(text)):
        if text[i]=='(': depth+=1
        elif text[i]==')':
            depth-=1
            if depth==0: return text[start:i].strip()
    return ''

def closure(name,funcs,seen=None):
    seen=set() if seen is None else seen
    if name in seen or name not in funcs: return ''
    seen.add(name); body=funcs[name]
    return body+'\n'+'\n'.join(closure(m[1],funcs,seen) for m in CALL.finditer(body) if m[1] in funcs)

def classify(e,op):
    code,cat=e.get('Code',''),e.get('Category',''); flags=[]
    def add(name,test):
        if test: flags.append(name)
    add('Redirect','EFFECT_TO_GRAVE_REDIRECT' in code and 'LOCATION_REMOVED' in e.get('Value',''))
    add('Rule',bool(re.search(r'EFFECT_(?:CANNOT_|DISABLE|IMMUNE_EFFECT|TO_GRAVE_REDIRECT)',code)))
    add('Negate',bool(re.search(r'Duel\.Negate(?:Activation|Effect|Summon|SpecialSummon)\s*\(',op) or re.search(r'CATEGORY_(?:NEGATE|DISABLE)',cat)))
    add('Remove',bool(re.search(r'Duel\.(?:Destroy|Remove|SendtoGrave|SendtoDeck|SendtoHand)\s*\(',op) or re.search(r'CATEGORY_(?:DESTROY|REMOVE|TOGRAVE|TODECK|TOHAND)',cat)))
    add('Engine',bool(re.search(r'Duel\.(?:SpecialSummon(?:Step)?|Summon|Draw|SendtoHand|SSet)\s*\(',op) or re.search(r'CATEGORY_(?:SPECIAL_SUMMON|DRAW|SEARCH)',cat)))
    add('Recur','LOCATION_GRAVE' in e.get('Range','') and 'Engine' in flags)
    add('Attribute','EFFECT_CHANGE_ATTRIBUTE' in code+' '+op)
    add('Direct','EFFECT_DIRECT_ATTACK' in code+' '+op)
    add('BattleProtection','EFFECT_INDESTRUCTABLE_BATTLE' in code)
    add('Boost',bool(re.search(r'EFFECT_(?:UPDATE|SET|SET_BASE)_ATTACK',code+' '+op) or 'CATEGORY_ATKCHANGE' in cat))
    return ', '.join(flags or ['Unknown'])

def analyze(cid,raw,source):
    text=raw.decode('utf-8-sig',errors='replace'); clean=mask(text); funcs,bad=functions(clean)
    initial=[name for name in funcs if name.endswith('.initial_effect')]
    effects=[]; dynamic=[]; unresolved=set(); seen=set()
    unresolved_registrations=[]; helper_calls=[]; pending=[]
    # Separate initial registrations from effects created during callbacks.
    # Both are source evidence, not unconditional effects on the live board.
    def scan(name, phase):
        key=(name,phase)
        if key in seen: return
        seen.add(key)
        body=funcs[name]; state={}
        destination=effects if phase=='initial' else dynamic
        events=sorted([(m.start(),0,m) for m in CREATE.finditer(body)]+[(m.start(),1,m) for m in SET.finditer(body)]+[(m.start(),2,m) for m in REGISTER.finditer(body)],key=lambda x:x[0])
        for _,typ,m in events:
            if typ==0:
                clone_missing=bool(m[2] and m[2] not in state)
                state[m[1]]=dict(state.get(m[2],{})) if m[2] else {}
                if clone_missing:
                    unresolved_registrations.append(dict(function=name,phase=phase,expression=m[0],reason='unknown_clone_source'))
            elif typ==1 and m[1] in state:
                state[m[1]][m[2]]=args(body,m.end())
            elif typ==2:
                if m[1] not in state:
                    unresolved_registrations.append(dict(function=name,phase=phase,expression=m[0],reason='untracked_effect_object'))
                    continue
                e=state[m[1]].copy(); desc=re.search(r'Stringid\s*\([^,]+,\s*(\d+)\s*\)',e.get('Description',''),re.I)
                roles=('Condition','Target','Operation','Cost','Value')
                callbacks={k:closure(e.get(k,''),funcs) for k in roles}
                # Keep complete, untruncated callback evidence. Existing schema-1
                # fields are retained for consumers of the short previews.
                complete={k:(e.get(k,'')+' '+callbacks[k]).strip() for k in roles}
                def evidence(k): return complete[k][:700]
                op=callbacks['Operation'] or e.get('Operation','')
                kind=classify(e,op)
                record=dict(description=int(desc[1]) if desc else -1,description_raw=e.get('Description',''),kind=kind,code=e.get('Code',''),type=e.get('Type',''),range=e.get('Range',''),condition=evidence('Condition'),target=evidence('Target'),value=evidence('Value'),operation=evidence('Operation'),cost=evidence('Cost'),targetRange=e.get('TargetRange',''),category=e.get('Category',''),countLimit=e.get('CountLimit',''),property=e.get('Property',''),reset=e.get('Reset',''),impact=[],registrationPhase=phase,registrationFunction=name,registrationOffset=m.start(),setters=e,callbackEvidence=complete)
                destination.append(record)
                for role in roles:
                    callback=e.get(role,'')
                    if callback in funcs: pending.append(callback)
                    elif callback.startswith('function'):
                        # Anonymous functions may register effects; they require
                        # separate lexical scope analysis before semantic use.
                        if REGISTER.search(callback):
                            unresolved_registrations.append(dict(function=name,phase=phase,expression=callback,reason='inline_callback_registration'))
        for m in CALL.finditer(body):
            fn=m[1]
            if fn in funcs and fn!=name: scan(fn,phase)
            elif fn.startswith(('aux.','Auxiliary.','Fusion.','Synchro.','Xyz.','Link.','Pendulum.','Ritual.','Spirit.','Gemini.','Union.','Skill.')):
                unresolved.add(fn)
                helper_calls.append(dict(function=name,phase=phase,helper=fn,arguments=args(body,m.end())))
    for name in initial: scan(name,'initial')
    # Callbacks referenced through SetOperation/SetCost/etc are not necessarily
    # called by initial_effect, so follow them explicitly.
    while pending:
        scan(pending.pop(),'callback')
    # Catch helper use within local filters and other functions even when static
    # call tracing could not resolve the path.
    for name,body in funcs.items():
        if any((name,phase) in seen for phase in ('initial','callback')): continue
        for m in CALL.finditer(body):
            fn=m[1]
            if fn.startswith(('aux.','Auxiliary.','Fusion.','Synchro.','Xyz.','Link.','Pendulum.','Ritual.','Spirit.','Gemini.','Union.','Skill.')):
                unresolved.add(fn)
                helper_calls.append(dict(function=name,phase='unresolved',helper=fn,arguments=args(body,m.end())))
    reasons=['static_extraction_not_semantic_verification']
    if bad: reasons.append('unbalanced_or_unsupported_block_structure')
    if not initial: reasons.append('no_named_initial_effect')
    if not effects: reasons.append('no_direct_registration_extracted')
    if unresolved: reasons.append('external_helper_semantics_not_expanded')
    if unresolved_registrations: reasons.append('unresolved_effect_registration')
    if dynamic: reasons.append('callback_registrations_require_path_verification')
    return dict(id=cid,sha=sha(raw),source=source,reviewed=False,effects=effects,dynamicEffects=dynamic,unknownReasons=reasons,helpers=sorted(unresolved),helperCalls=helper_calls,unresolvedRegistrations=unresolved_registrations)

def official_entries(official):
    if official.is_dir():
        for path in sorted(official.rglob('*.lua')):
            if path.is_file():
                yield path.relative_to(official).as_posix(), path.read_bytes()
    else:
        with zipfile.ZipFile(official) as z:
            for entry in z.infolist():
                if not entry.is_dir() and entry.filename.lower().endswith('.lua'):
                    yield entry.filename, z.read(entry)

def source_fingerprint(official):
    # Include helpers as well: their changes can change card semantics.
    h=hashlib.sha256()
    if not official.is_dir():
        with official.open('rb') as f:
            for chunk in iter(lambda:f.read(1024*1024),b''): h.update(chunk)
        return h.hexdigest()
    for name,raw in official_entries(official):
        encoded=name.encode('utf-8')
        h.update(len(encoded).to_bytes(8,'little'));h.update(encoded)
        h.update(len(raw).to_bytes(8,'little'));h.update(raw)
    return h.hexdigest()

def live_sources(root):
    """Match the WindBot resolver's documented priority; do not assume this is
    proof of the core's load order when its host uses different settings."""
    official=root/'Data'/'script.zip'
    expansion=root/'Expansions'
    loose=expansion/'script'
    sources=[official]
    if expansion.is_dir():
        sources.extend(sorted((p for p in expansion.iterdir() if p.is_file() and p.suffix.lower()=='.ypk'),
                              key=lambda p: str(p).lower()))
    if loose.is_dir():
        sources.append(loose)
    return sources

def combined_fingerprint(sources):
    if len(sources)==1:
        return source_fingerprint(sources[0])
    h=hashlib.sha256()
    for source in sources:
        h.update(source.name.encode('utf-8')+b'\0')
        h.update(source_fingerprint(source).encode('ascii')+b'\0')
    return h.hexdigest()

def load_sources(sources):
    selected={}; overrides=[]; counts=[]
    for source_path in sources:
        count=0
        for name,raw in official_entries(source_path):
            m=CARD.search(name)
            if not m: continue
            cid=int(m[1]); source=source_path.name+'!'+name
            if cid in selected:
                overrides.append(dict(id=cid,previous=selected[cid][1],winner=source,changed=selected[cid][0]!=raw))
            selected[cid]=(raw,source);count+=1
        counts.append(dict(source=source_path.name,cardScripts=count))
    return selected,counts,overrides

def load(official):
    return load_sources([official])

def atomic_json(path, data):
    path.parent.mkdir(parents=True,exist_ok=True)
    fd,tmp=tempfile.mkstemp(prefix=path.name+'.',dir=path.parent)
    try:
        with os.fdopen(fd,'w',encoding='utf-8',newline='\n') as f:
            json.dump(data,f,ensure_ascii=False,separators=(',',':'))
            f.write('\n')
        os.replace(tmp,path)
    finally:
        if os.path.exists(tmp): os.unlink(tmp)

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--root',type=Path);p.add_argument('--official',type=Path);p.add_argument('--output',type=Path,default=Path(__file__).resolve().with_name('cards.generated.json'));p.add_argument('--force',action='store_true');p.add_argument('--check',action='store_true');p.add_argument('--live',action='store_true',help='Include sorted expansion YPKs and loose scripts from --root or MDPRO4_ROOT');a=p.parse_args()
    official=a.official or (a.root/'Data'/'script.zip' if a.root else None)
    if not official and os.environ.get('MDPRO4_ROOT'):
        official=Path(os.environ['MDPRO4_ROOT'])/'Data'/'script.zip'
    if not official: p.error('provide --root, --official or MDPRO4_ROOT')
    if not official.exists(): p.error('official script archive/directory missing: '+str(official))
    if a.live:
        if a.official: p.error('--live requires --root or MDPRO4_ROOT rather than --official')
        root=a.root or Path(os.environ['MDPRO4_ROOT'])
        sources=live_sources(root)
    else:
        sources=[official]
    fingerprint=combined_fingerprint(sources)
    scope='live-resolver' if a.live else 'official-only'
    generator=hashlib.sha256(Path(__file__).read_bytes()).hexdigest()
    stamp=a.output.with_name('build-stamp.json')
    expected={'archive_sha256':fingerprint,'generator_sha256':generator,'scope':scope}
    try:
        previous=json.loads(stamp.read_text(encoding='utf-8'))
        current=all(previous.get(k)==v for k,v in expected.items()) and a.output.is_file() and previous.get('output_sha256')==hashlib.sha256(a.output.read_bytes()).hexdigest()
    except (OSError,ValueError): current=False
    if a.check:
        if not current: p.exit(1,'KB stale or missing\n')
        print('KB current');return
    if current and not a.force:
        print('KB current; generation skipped');return
    selected,counts,overrides=load_sources(sources)
    if not selected: p.error('no official c<ID>.lua scripts found')
    cards=[analyze(cid,*selected[cid]) for cid in sorted(selected)]
    if combined_fingerprint(live_sources(root) if a.live else sources)!=fingerprint: p.exit(1,'Scripts changed during generation; rerun.\n')
    report=dict(sources=counts,uniqueCards=len(cards),overrides=len(overrides),changedOverrides=sum(x['changed'] for x in overrides),cardsWithExtractedEffects=sum(bool(c['effects']) for c in cards),cardsWithoutExtractedEffects=sum(not c['effects'] for c in cards),effectProfiles=sum(len(c['effects']) for c in cards),callbackEffectProfiles=sum(len(c['dynamicEffects']) for c in cards),unresolvedRegistrationSites=sum(len(c['unresolvedRegistrations']) for c in cards),cardsWithHelperReferences=sum(bool(c['helperCalls']) for c in cards),reviewedCards=0,kinds=dict(Counter(k.strip() for c in cards for e in c['effects'] for k in e['kind'].split(','))),overrideDetails=overrides)
    a.output.parent.mkdir(parents=True,exist_ok=True)
    atomic_json(a.output,dict(schema=1,source={'scope':scope,'status':'generated hypotheses; not verified semantics','hash_algorithm':'git-blob-sha1','archive_sha256':fingerprint},cards=cards))
    atomic_json(a.output.with_name('build-report.json'),report)
    atomic_json(stamp,dict(expected,output_sha256=hashlib.sha256(a.output.read_bytes()).hexdigest()))
    print(json.dumps({k:v for k,v in report.items() if k!='overrideDetails'},indent=2))
if __name__=='__main__': main()

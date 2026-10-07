#!/usr/bin/env python3
"""List the English text the game can show that has no Chinese yet (a helper for src/i18n/zh).

Scans the engine (C#) and the client (TS/TSX) for string literals and interpolated templates that look like text for
people, and prints those not already covered by a key in the zh tables (tools/out/i18n-keys.txt, written by the
client's DEV build via window.__i18n, or empty). Usage: python3 tools/i18n/extract.py [cs|ts] > out.txt"""
import os, re, sys, json

root = os.path.join(os.path.dirname(__file__), '..', '..')

def cs_strings(src):
    """C# string literals: plain text as is, interpolated ones with each hole as {0}, {1}…"""
    i, n = 0, len(src)
    out = []
    while i < n:
        c = src[i]
        if src.startswith('//', i):
            j = src.find('\n', i); i = n if j < 0 else j; continue
        if src.startswith('/*', i):
            j = src.find('*/', i); i = n if j < 0 else j + 2; continue
        if c == "'":
            # char literal
            j = i + 1
            while j < n and src[j] != "'":
                j += 2 if src[j] == '\\' else 1
            i = j + 1; continue
        interp = src.startswith('$"', i) or src.startswith('$@"', i) or src.startswith('@$"', i)
        if c == '"' or interp:
            start = src.index('"', i) + 1
            j = start; text = ''; holes = 0
            while j < n and src[j] != '"':
                ch = src[j]
                if ch == '\\':
                    esc = src[j + 1]
                    text += {'n': '\n', 't': '\t', '"': '"', '\\': '\\'}.get(esc, esc); j += 2; continue
                if interp and ch == '{':
                    if src.startswith('{{', j): text += '{'; j += 2; continue
                    depth = 1; k = j + 1
                    while k < n and depth:
                        if src[k] == '{': depth += 1
                        elif src[k] == '}': depth -= 1
                        elif src[k] == '"':
                            k += 1
                            while k < n and src[k] != '"':
                                k += 2 if src[k] == '\\' else 1
                        k += 1
                    out.extend(cs_strings(src[j + 1:k - 1]))  # the strings inside the hole ("in favour" : "against")
                    text += '{%d}' % holes; holes += 1; j = k; continue
                if interp and src.startswith('}}', j): text += '}'; j += 2; continue
                text += ch; j += 1
            out.append(text)
            i = j + 1; continue
        i += 1
    return out

def looks_like_text(s):
    t = re.sub(r'\{\d\}', '', s).strip()
    if not re.search(r'[A-Za-z]{2}', t): return False
    if re.fullmatch(r'[a-z0-9_\-:.]+', t): return False          # ids, keys
    if re.fullmatch(r'[A-Z]{2,4}', t): return False               # tags
    if re.search(r'\.(cs|json|png|bin|gz|bytes)\b', t): return False
    if re.fullmatch(r'[#a-zA-Z0-9]{3,8}', t) and t.startswith('#'): return False
    if t.startswith('{') or t.startswith('['): return False
    return True

def ts_strings(src):
    out = []
    # JSX text between tags
    for m in re.finditer(r'>([^<>{}]*[A-Za-z][^<>{}]*)<', src):
        s = ' '.join(m.group(1).split())
        if s: out.append(s)
    # string and template literals
    for m in re.finditer(r"'((?:[^'\\\n]|\\.)*)'|\"((?:[^\"\\\n]|\\.)*)\"|`((?:[^`\\]|\\.)*)`", src):
        s = m.group(1) if m.group(1) is not None else m.group(2) if m.group(2) is not None else m.group(3)
        if m.group(3) is not None:
            k = [0]
            def hole(_):
                k[0] += 1; return '{%d}' % (k[0] - 1)
            s = re.sub(r'\$\{(?:[^{}]|\{[^{}]*\})*\}', hole, s)
        out.append(s)
    return out

def main():
    which = sys.argv[1] if len(sys.argv) > 1 else 'cs'
    seen = set()
    if which == 'cs':
        dirs = ['IronFront/Assets/IronFront/Core/Sim', 'IronFront/Assets/IronFront/Core/Data', 'tools/Web']
        skip = {'ProvinceData.Raw.cs', 'EventsHistorical.cs', 'History.cs', 'RailwayData.cs', 'LeaderData.cs', 'NationData.cs', 'ProvinceData.cs'}
        for d in dirs:
            for f in sorted(os.listdir(os.path.join(root, d))):
                if not f.endswith('.cs') or f in skip: continue
                src = open(os.path.join(root, d, f), encoding='utf-8').read()
                items = [s for s in cs_strings(src) if looks_like_text(s) and s not in seen]
                if items:
                    print('### ' + f)
                    for s in items:
                        seen.add(s); print(json.dumps(s, ensure_ascii=False))
    else:
        base = os.path.join(root, 'iron-front/src')
        for dp, _, fs in os.walk(base):
            if 'i18n' in os.path.relpath(dp, base): continue
            for f in sorted(fs):
                if not (f.endswith('.tsx') or f.endswith('.ts')): continue
                src = open(os.path.join(dp, f), encoding='utf-8').read()
                items = [s for s in ts_strings(src) if looks_like_text(s) and s not in seen]
                if items:
                    print('### ' + os.path.relpath(os.path.join(dp, f), base))
                    for s in items:
                        seen.add(s); print(json.dumps(s, ensure_ascii=False))

main()

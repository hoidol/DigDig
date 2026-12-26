#!/usr/bin/env python3
# 앱 용량 줄이기: 폰트 원본(Tools/FontSource) → 쓰는 글자만 남긴 폰트를 Assets 원래 자리에 씀 (meta·GUID 유지)
#   python3 Tools/subset-fonts.py        (필요: pip3 install --user fonttools)
# 남기는 글자 = 언어별 상용 글자(닉네임·클리어 팁 같은 사용자 입력 대비) + 게임 안 모든 글자(CSV·프리팹·씬·코드 문자열)
#   CJK: 간체 GB2312 · 번체 Big5 상용(1수준) · 일본 JIS X 0208(1·2수준) + 가나·기호
#   hippie: 한글 KS X 1001 2350자 + 영문·기호 (없는 글자는 hippie SDF의 Fallback = Main_Regular로 보임)
# 새 번역·문구를 추가해서 폰트에 없는 글자가 생기면 다시 실행 → Unity 메뉴 Tools/Translate/Clear Subset Font Atlases
import os, re, sys, glob
from fontTools import subset
from fontTools.ttLib import TTFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, 'Tools/FontSource')

def rng(a, b):
    return set(range(a, b + 1))

# (2026-12-24) 베트남어 글자 (닉네임 입력 대비): 라틴 확장 A(ă đ ĩ ũ ơ ư) · 성조 조합 기호 · 라틴 확장 추가(ạ ầ ữ …)
VIETNAMESE = set(range(0x100, 0x180)) | set(range(0x1A0, 0x1B1)) | set(range(0x300, 0x324)) | set(range(0x1EA0, 0x1EFA))
# 공통 기호 (영문·라틴·문장부호·화살표·도형·원문자·전각)
COMMON = (rng(0x20, 0x7E) | rng(0xA0, 0xFF) | rng(0x2000, 0x206F) | rng(0x20A0, 0x20BF) | rng(0x2100, 0x214F)
          | rng(0x2190, 0x21FF) | rng(0x2200, 0x22FF) | rng(0x2460, 0x24FF) | rng(0x2500, 0x25FF) | rng(0x2600, 0x27BF)
          | rng(0x3000, 0x303F) | rng(0xFF00, 0xFFEF)
          | VIETNAMESE)
KANA = rng(0x3040, 0x30FF) | rng(0x31F0, 0x31FF)
HAN = rng(0x3400, 0x4DBF) | rng(0x4E00, 0x9FFF) | rng(0xF900, 0xFAFF)
HANGUL = rng(0xAC00, 0xD7A3)

def encodable(cands, codec, ok=lambda b: True):
    out = set()
    for c in cands:
        try:
            b = chr(c).encode(codec)
        except UnicodeEncodeError:
            continue
        if ok(b):
            out.add(c)
    return out

GB2312 = encodable(HAN, 'gb2312')
BIG5_L1 = encodable(HAN, 'big5', lambda b: len(b) == 2 and 0xA440 <= int.from_bytes(b, 'big') <= 0xC67E)
JIS0208 = encodable(HAN, 'shift_jis')
KSX1001 = encodable(HANGUL, 'euc_kr', lambda b: len(b) == 2)  # 8바이트 조합 표기 제외 = 완성형 2350자

def game_chars():
    """게임 안 화면 글씨에 쓰일 수 있는 모든 글자"""
    s = set()
    def add_text(t):
        s.update(ord(ch) for ch in t)
        for h in re.findall(r'\\u([0-9a-fA-F]{4})', t):  # 프리팹·씬 YAML의 "\uAC15" 표기
            s.add(int(h, 16))
    pats = ['Assets/Json/**/*.csv', 'Assets/1.Scripts/**/*.cs', 'Assets/3.Prefabs/**/*.prefab', 'Assets/4.Scenes/*.unity',
            'Assets/Resources/**/*.prefab', 'Assets/Resources/**/*.asset']
    for p in pats:
        for f in glob.glob(os.path.join(ROOT, p), recursive=True):
            if f.endswith(' SDF.asset'):
                continue
            with open(f, encoding='utf-8', errors='ignore') as h:
                add_text(h.read())
    return {c for c in s if c >= 0x20}

TARGETS = [
    # (원본, 결과, 남길 글자)
    ('NotoSansSC-Medium.otf', 'Assets/Resources/Font/CJK/NotoSansSC-Medium.otf', COMMON | KANA | GB2312),
    ('NotoSansTC-Medium.otf', 'Assets/Resources/Font/CJK/NotoSansTC-Medium.otf', COMMON | KANA | BIG5_L1),
    ('NotoSansJP-Medium.otf', 'Assets/Resources/Font/CJK/NotoSansJP-Medium.otf', COMMON | KANA | JIS0208),
    ('hippie.ttf', 'Assets/Font/hippie.ttf', COMMON | KSX1001 | rng(0x3130, 0x318F)),
]

def main():
    used = game_chars()
    print(f'게임 글자 {len(used)}개')
    for src, dst, chars in TARGETS:
        sp = os.path.join(SRC, src)
        dp = os.path.join(ROOT, dst)
        if not os.path.exists(sp):
            sys.exit(f'원본 없음: {sp}')
        cmap = TTFont(sp, lazy=True).getBestCmap()
        want = (chars | used) & set(cmap)
        opts = subset.Options()
        opts.name_IDs = ['*']
        opts.name_languages = ['*']
        opts.notdef_outline = True
        opts.layout_features = ['*']
        opts.hinting = 'hippie' in src  # CFF(Noto) 힌팅은 SDF에 쓸모없음
        f = TTFont(sp)
        s = subset.Subsetter(opts)
        s.populate(unicodes=want)
        s.subset(f)
        f.save(dp)
        print(f'{src}: {os.path.getsize(sp)/1e6:.1f}MB → {os.path.getsize(dp)/1e6:.1f}MB (글자 {len(want)}/{len(cmap)})'
          )

if __name__ == '__main__':
    main()

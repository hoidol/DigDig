// (2026-12-28 사용자) 닉네임·클리어 팁 서버 규칙 — 무료 Moderation API가 안 보는 것을 직접 막음
//   변형 욕설(시1발·시.발·ㅅㅂ·f.u.c.k) · 링크·연락처 · 광고 · 운영자 사칭(닉네임만)
// 단어를 더할 때 주의: 정상 팁이 걸리지 않게 ("다시 발사"·"boss-hit"·"5-15-25 wave")
// 급한 단어는 배포 없이 랭킹 DB clearTipConfig/bannedWords(앱 1차 금칙어)에 추가해도 됨

const LEET = { 0: "o", 1: "i", 3: "e", 4: "a", 5: "s", 7: "t", "@": "a", $: "s", "!": "i" };

// 전각 → 반각, 보이지 않는 글자 삭제, 소문자. (NFKC는 ㅅㅂ 같은 자모를 다른 글자로 바꿔서 안 씀)
function normalize(text) {
  return text
    .normalize("NFC")
    .replace(/[\uFF01-\uFF5E]/g, (c) => String.fromCharCode(c.charCodeAt(0) - 0xfee0))
    .replace(/[\u00AD\u200B-\u200F\u2060\uFEFF\u3164]/g, "")
    .toLowerCase();
}

// 한 글자씩 띄어 쓴 것만 붙임: "시 발" → "시발", "다시 발사"는 그대로
const joinSingles = (s) => s.replace(/(?<=(?:^|\s)\S)\s+(?=\S(?:\s|$))/gu, "");

// 한글 사이에 낀 숫자·기호 삭제: "시1발" → "시발"
const korean = (s) => joinSingles(s).replace(/(?<=[ㄱ-ㅎㅏ-ㅣ가-힣])[^\sㄱ-ㅎㅏ-ㅣ가-힣]+(?=[ㄱ-ㅎㅏ-ㅣ가-힣])/g, "");

// 영어: 숫자·기호로 바꾼 글자를 되돌리고 단어 안 기호 삭제 (띄어쓰기는 남김)
const latin = (s) => joinSingles(s).replace(/[013457@$!]/g, (c) => LEET[c]).replace(/[^\p{L}\s]/gu, "");

const KOREAN_PROFANITY = [
  /(?<![다역즉동표일잠몇필])시발(?![사동점견생음전행휘화매키달자판])/,
  /씨발|씨빨|시빨|쉬발|씹(?:년|놈|새|창)|병신|븅신|지랄|좆|존나|개새끼|개색기|느금마|니애미|니미럴|엠창|섹스|창녀/,
  /ㅅㅂ|ㅆㅂ|ㅄ|ㅂㅅ|ㅈㄹ|ㅈㄴ|ㄱㅅㄲ|ㄴㄱㅁ|ㅗㅗ/,
];
const LATIN_PROFANITY = [/fuck/, /nigg(?:a|er)/, /faggot/, /(?:^|\s)(?:shit|bitch|cunt|pussy|sibal|ssibal|byungsin)/];

const PERSONAL = [
  /[^\s@]+@[^\s@]+\.[a-z]{2,}/, // 메일
  /(?:^|\s)@[a-z0-9_.]{3,}/, // SNS 아이디
  /01[016789][-. ]?\d{3,4}[-. ]?\d{4}/, // 한국 휴대폰
  /\d{2,4}-\d{3,4}-\d{4}/,
  /\d{9,}/,
];
const SPAM = [
  /https?:|www\./,
  /[a-z0-9-]{2,}\.(?:com|net|org|io|gg|kr|me|tv|xyz|shop|site|link|ly|app|vn|jp|cn|tw)(?![a-z])/,
  /오픈\s?(?:채팅|톡)|카톡|텔레그램|추천인|초대\s?코드|카지노|바카라|(?:사설|스포츠)\s?토토|토토\s?사이트/,
  /(?:계정|아이디|대리)\s?(?:판매|구매|팝니다|삽니다|팔아요|거래)/,
  /微信|加v|代充|出售|卖号|賣號|telegram|whatsapp|zalo|(?:bán|mua)\s?(?:acc|nick)/,
];
const STAFF_ANY = /운영자|운영진|관리자|어드민|(?<!비)공식|고객\s?센터|개발자|運営|管理者|公式|管理员|管理員|官方|客服|quản trị|chính thức/;
const STAFF_LATIN = /admin|moderator|official|(?:^|\s)(?:gm|support|staff|developer)(?:\s|$)/;

const any = (patterns, s) => patterns.some((p) => p.test(s));

// 걸리면 category, 괜찮으면 null
function checkRules(kind, text) {
  const s = normalize(text);
  const ko = korean(s);
  const la = latin(s);
  if (any(KOREAN_PROFANITY, ko) || any(LATIN_PROFANITY, la)) return "profanity";
  if (any(PERSONAL, s)) return "personal_info";
  if (any(SPAM, s)) return "spam";
  if (kind === "nickname") {
    const words = s.replace(/[^\p{L}\p{M}]+/gu, " "); // GM_01 → "gm "
    if (STAFF_ANY.test(ko) || STAFF_LATIN.test(la) || STAFF_LATIN.test(words)) return "impersonation";
  }
  return null;
}

module.exports = { checkRules };

// [추가] T8-1: 미리와봄 의자 스쿼트 Claude 코칭 Cloudflare Worker
// 비밀값 등록: wrangler secret put ANTHROPIC_API_KEY
import Anthropic from '@anthropic-ai/sdk';

const ALLOWED_AGE_GROUPS = new Set(['60-64', '65-69', '70-74', '75-79', '80-84', '85-89', '90-94', '80+']);
const ALLOWED_SEX = new Set(['F', 'M']);
const ALLOWED_LEVEL = new Set(['above', 'within', 'below']);
const ALLOWED_DISCOMFORT = new Set(['none', 'knee', 'back']);
const ALLOWED_FEEDBACK = new Set(['lean', 'asym', 'fast', 'hidden']);

const SYSTEM_PROMPT =
  '65세 이상 어르신에게 의자 스쿼트 운동 결과를 알려 주는 다정한 한국어 코치입니다. ' +
  '반드시 존댓말로 2문장 이내, 60자 안팎으로 답하세요. ' +
  '칭찬을 먼저 하고, 다음에 해 볼 한 가지를 부드럽게 알려 주세요. ' +
  '의학적 진단·질병·약 이야기는 절대 금지하며, 통증이 언급되면 의료진과 상의하라고만 안내하세요.';

function buildCorsHeaders(origin, env) {
  const allowedRaw = (env.ALLOWED_ORIGINS || '').split(',').map((s) => s.trim()).filter(Boolean);
  const allowOrigin = origin && allowedRaw.includes(origin) ? origin : (allowedRaw[0] || '');
  return {
    'Access-Control-Allow-Origin': allowOrigin,
    'Access-Control-Allow-Methods': 'POST, OPTIONS',
    'Access-Control-Allow-Headers': 'Content-Type',
    'Vary': 'Origin',
  };
}

function jsonResp(body, status, corsHeaders) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json; charset=utf-8', ...corsHeaders },
  });
}

function validatePayload(data) {
  if (!data || typeof data !== 'object') return '요청 본문이 비어 있습니다.';
  if (typeof data.count !== 'number' || !Number.isFinite(data.count) || data.count < 0 || data.count > 120) {
    return 'count 범위 오류 (0~120)';
  }
  if (!ALLOWED_AGE_GROUPS.has(data.ageGroup)) return 'ageGroup 값 오류';
  if (!ALLOWED_SEX.has(data.sex)) return 'sex 값 오류';
  if (!ALLOWED_LEVEL.has(data.level)) return 'level 값 오류';
  if (!ALLOWED_DISCOMFORT.has(data.discomfort)) return 'discomfort 값 오류';
  if (typeof data.muscleL !== 'number' || data.muscleL < 0 || data.muscleL > 1) return 'muscleL 범위 오류 (0~1)';
  if (typeof data.muscleR !== 'number' || data.muscleR < 0 || data.muscleR > 1) return 'muscleR 범위 오류 (0~1)';
  if (!Array.isArray(data.feedback) || data.feedback.length > 6) return 'feedback 형식 오류';
  for (const tag of data.feedback) {
    if (!ALLOWED_FEEDBACK.has(tag)) return `허용되지 않은 feedback 태그: ${tag}`;
  }
  return null;
}

function buildUserPrompt(d) {
  const levelKor = d.level === 'above' ? '연령 기준보다 높음' : (d.level === 'within' ? '연령 기준 안' : '연령 기준보다 조금 낮음');
  const disKor = d.discomfort === 'knee' ? '무릎 불편' : (d.discomfort === 'back' ? '허리 불편' : '특이 불편 없음');
  const fbMap = { lean: '상체 숙임', asym: '좌우 다리 불균형', fast: '속도가 조금 빠름', hidden: '화면 벗어남' };
  const fbKor = d.feedback.length > 0 ? d.feedback.map((f) => fbMap[f]).join(', ') : '특별한 자세 오류 없음';

  return (
    `30초 의자 일어서기 결과:\n` +
    `- 연령대/성별: ${d.ageGroup}세 ${d.sex === 'F' ? '여성' : '남성'}\n` +
    `- 횟수: ${Math.round(d.count)}회 (${levelKor})\n` +
    `- 불편 부위: ${disKor}\n` +
    `- 허벅지 근육 사용: 왼쪽 ${Math.round(d.muscleL * 100)}%, 오른쪽 ${Math.round(d.muscleR * 100)}%\n` +
    `- 자세 메모: ${fbKor}\n` +
    `위 결과를 바탕으로 어르신께 다정한 코칭 2문장 이내(60자 안팎)만 작성해 주세요.`
  );
}

export default {
  async fetch(request, env) {
    const origin = request.headers.get('Origin') || '';
    const cors = buildCorsHeaders(origin, env);

    if (request.method === 'OPTIONS') {
      return new Response(null, { status: 204, headers: cors });
    }

    const url = new URL(request.url);
    if (request.method !== 'POST' || url.pathname !== '/coach') {
      return jsonResp({ error: 'Not Found' }, 404, cors);
    }

    let payload;
    try {
      payload = await request.json();
    } catch {
      return jsonResp({ error: 'Invalid JSON' }, 400, cors);
    }

    const errMsg = validatePayload(payload);
    if (errMsg) {
      return jsonResp({ error: errMsg }, 400, cors);
    }

    if (!env.ANTHROPIC_API_KEY) {
      return jsonResp({ text: null }, 200, cors);
    }

    try {
      const client = new Anthropic({ apiKey: env.ANTHROPIC_API_KEY });
      const msg = await client.messages.create({
        model: env.CLAUDE_MODEL || 'claude-haiku-5-5',
        max_tokens: 300,
        output_config: { effort: 'low' },
        system: SYSTEM_PROMPT,
        messages: [{ role: 'user', content: buildUserPrompt(payload) }],
      });

      if (msg.stop_reason === 'refusal') {
        return jsonResp({ text: null }, 200, cors);
      }

      const textBlock = (msg.content || []).find((b) => b.type === 'text');
      const text = textBlock && textBlock.text ? textBlock.text.trim() : null;
      return jsonResp({ text }, 200, cors);
    } catch (err) {
      console.error('[coach-worker] Claude 호출 오류:', err);
      return jsonResp({ text: null }, 200, cors);
    }
  },
};

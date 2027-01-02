# 사기꾼의 저울 · Cloudflare Workers 영어 음성

컴온판에서 대꾸를 보내면 담판 Worker가 한국어 자막과 계약 조건을 먼저 돌려준다. 일회용 음성 요청을 검사한 뒤 `CARTESIA_TTS` 비공개 연결로 배역과 보스의 영어 대사 한 줄을 보낸다. 음성 Worker는 Cartesia Sonic 3.6에서 WAV를 받아 돌려준다. 플레이어의 입력, 한국어 자막, 기기 식별자와 Gemini 인증 정보는 음성 Worker로 보내지 않는다.

`server.mjs`의 진입점은 `export default { async fetch(request, env, ctx) }`다. 서버를 상시 실행하거나 주기적으로 호출할 필요가 없다. Node.js는 개발용 검사, 설정 생성, 배포 도구에만 사용한다.

## 1. 비공개 음성 Worker 배포

이미 승인된 Cloudflare 계정과 환경에서 진행한다. 배포 권한이 없다면 아래 `--dry-run`까지만 실행한다. 로컬 검사에는 공급자 계정이 필요 없다.

1. 프로젝트에서는 `tools/voice-worker/english` 폴더로 이동한다. 단일 파일 배포 ZIP은 풀어서 `worker.js`와 `wrangler.toml`이 있는 폴더로 이동한다. ZIP의 진입점은 두 모듈을 합친 `worker.js`다. 두 방식 중 하나를 사용한다.
2. `wrangler.toml`의 이름 `riggedscale-english`, `workers_dev = false`, `preview_urls = false`와 `TTS_LIMIT`의 네임스페이스를 확인한다. `37016`이 같은 계정에서 다른 한도에 쓰이면 미사용 번호로 바꾼다. 외부 경로를 추가하지 않는다.
3. Node.js 24와 Wrangler 4로 묶음과 바인딩 구성을 검사한다.

```sh
npx wrangler@4.177.0 deploy --dry-run --config wrangler.toml
```

4. 승인된 계정에서 비공개 Worker를 배포한다. 같은 이름이 있으면 먼저 배포 대상을 확인한다. 이미 같은 계정에서 쓰는 다른 서비스를 덮어쓰지 않는다.

```sh
npx wrangler@4.177.0 whoami
npx wrangler@4.177.0 deploy --config wrangler.toml
```

5. Cloudflare 대시보드에서 **Workers & Pages → riggedscale-english → Settings → Variables and Secrets → Add → Secret**을 선택한다. 이름은 **CARTESIA_API_KEY**로 지정하고 값은 이 대시보드 입력란에만 등록한 뒤 **Deploy**를 누른다. 일반 변수, 명령줄, 로컬 환경 파일, Wrangler 설정, Unity, 채팅에 값을 복사하지 않는다. `Settings → Domains & Routes`에서 공개 주소와 미리보기가 꺼져 있는지 확인한다.
6. 게임 Worker에 **Service binding**을 추가한다. 변수명은 `CARTESIA_TTS`, 대상은 `riggedscale-english`다. Wrangler로 게임 Worker를 관리한다면 아래 항목을 기존 설정에 유지한다. 다음 배포 시 대시보드에서만 추가한 바인딩이 유실될 수 있다.

```toml
[[services]]
binding = "CARTESIA_TTS"
service = "riggedscale-english"
```

게임 Worker의 코드도 이번 버전으로 바꾼다. `tools/voice-worker/wrangler.example.toml`은 기본 비활성 예제다. 기존 `VOICE_KV`, SQLite Durable Object `VOICE_LIMIT`, 허용 빌드·플랫폼·출처와 예산을 보존한다. 영어 경로는 게임 Worker에 Cartesia 키가 없어도 작동한다. 기존 담판 Worker의 Gemini 설정은 그대로 둔다. 비공개 음성 Worker에는 KV, Gemini 키, 별도 도메인이 필요 없다.

`BOSS_ENGLISH_ONLY=1`을 유지한다. 승인된 사용량과 공급자의 초과 과금 차단을 확인한 환경에서만 `BOSS_ENABLED`, `BOSS_TALK_ENABLED`, `BOSS_TTS_ENABLED`, `LIVE_ENABLED` 및 한도를 설정한다. `BOSS_CREDITS_ONLY`와 `OVERAGE_DISABLED`는 운영자가 실제 상태를 확인한 뒤 설정하는 보호 장치다. 이 값으로 공급자 요금제가 바뀌지는 않는다. 두 빌드 허용 목록 `ALLOWED_BUILDS`와 `BOSS_TALK_BUILDS`에 출품 빌드명이 있어야 한다. 세부 사항은 프로젝트의 `tools/voice-worker/BOSS.md`를 따른다.

### Windows 촬영 전 연결 설정 확인

Unity의 `BossTalk.json`, 게임 Worker, 내부 음성 Worker가 같은 연결을 쓰는지 **외부 호출 없이** 확인할 수 있다. Python 3.11 이상으로 `tools/voice-worker` 폴더에서 실행한다. 이번 저장소의 단일 환경 TOML 설정을 기준으로 한다. 명령에는 키를 넣지 않는다.

```sh
python3 -I -B check_connection.py wrangler.toml english/wrangler.toml ../../Assets/RiggedScale/Resources/BossTalk.json
```

- 초기 `wrangler.example.toml`은 비활성이므로 `BLOCKED`가 정상이다. 검사기는 설정을 수정하지 않으며 파일 내용이나 경로를 출력하지 않는다. 주소 예시, 배역 버전, 빌드 허용 목록, 비공개 음성 서비스 바인딩, Windows 대상, KV 및 호출 상한을 확인한다.
- `one-turn-reservation`은 모델 한도가 한 번의 예약에도 모자란다는 뜻이다. `one-full-reply`는 가장 긴 허용 답변 60자를 보장할 수 없는 경우다. 실제 사용량을 확인하지 않고 한도를 올리지 않는다.
- 승인된 촬영용 빌드에서만 명령 끝에 `--proof`를 붙인다. 이때 `BOSS_PROOF_BUILD`가 클라이언트와 일치해야 한다. 평상시에는 이 값을 비워서 촬영 기록이 남지 않게 한다.
- `CONFIG_ONLY`는 정적인 설정이 서로 맞는다는 뜻이다. DNS, 실제 비공개 경로와 리소스, 대시보드 Secret, 공급자의 잔액과 초과 요금 차단, 녹음 파일과 실재생은 확인하지 않는다. 별도로 Wrangler 묶음 검사와 플레이 녹화를 진행한다.

## 2. 요청과 응답

`POST /tts`와 기존 `POST /v1/boss/voice`가 같은 형식을 받는다. 이 두 주소는 음성 Worker 내부 경로다. Unity의 기존 `/v1/boss/voice`는 담판 Worker에서 발행된 일회용 티켓도 검사한다. Unity 설정은 계속 **게임 Worker**를 가리켜야 한다.

```json
{"boss":"lender","text":"Your gold is light. Try again."}
```

- `Content-Type: application/json`을 사용한다. 두 필드만 허용하며 전체 본문은 1,024바이트, 영어 문장은 160자 이하다. 실제 담판에서는 승인된 60자·9단어·4초 이내의 대사만 사용한다.
- `POST https://api.cartesia.ai/tts/bytes`에 모델 `sonic-3.6`, 버전 `2026-08-14`, 언어 `en`을 고정한다. 응답은 `audio/wav`, 24 kHz, 16비트 리틀 엔디언 모노 PCM이다. 최대 20초로 제한하며 스트리밍 길이 표기와 부가 청크를 정규화한다.
- `GET /healthz`는 서비스 바인딩을 통해 호출한다. 200은 Secret 등록, 503은 설정 누락을 뜻한다. 음성 합성이나 유효성·잔액 조회는 하지 않는다. CORS 설정은 접근 권한을 대체하지 않는다. 이 Worker를 공개 주소에 연결하면 임의 합성 비용이 발생할 수 있다.
- 게임 Worker가 바인딩을 찾지 못하면 음성을 요청하지 않는다. 합성 실패 시 재시도 없이 한국어 자막과 판정을 유지한다. 심사 중 긴급히 실시간 합성을 끄려면 게임 Worker에서 `BOSS_TTS_ENABLED`를 `0`으로 바꾼다. 번들 첫 음성과 자막은 그대로 남는다.

| boss | 배역 | 고정 voice_id |
| --- | --- | --- |
| lender | 고리대금업자 | b24f41fd-00a3-4cd8-992a-a0c9f13f3ef1 |
| appraiser | 감정사 | aa2cafe9-97ba-4052-ac3c-875000f95212 |
| captain | 밀수선장 | 55f006ff-520f-4413-8c01-b37d4555b194 |
| zealot | 광신도 | 630ed21c-2c5c-41cf-9d82-10a7fd668370 |
| devil | 악마 | 5ee9feff-1265-424a-9d7f-8e4d431a12c7 |

| 상태 | 확인할 사항 |
| --- | --- |
| 400 / 413 / 415 | 영어·배역·필드, 크기, 미디어 형식 |
| 403 / 404 / 405 | 주소, 출처, 버전, 인증 헤더, 메서드 |
| 429 | 동시 중복, 호출 한도 또는 공급자 제한 |
| 502 | 공급자 오류, 리디렉션 또는 잘못된 WAV |
| 503 | Secret 누락 또는 서비스 설정 오류 |
| 504 | 응답 지연. 음성 Worker는 최대 2.3초, 담판 경로는 남은 시간을 반영해 더 일찍 취소 |

### 담판에서 정한 말투

Unity는 `boss`와 `text`만 보낸다. 게임 Worker가 일회용 티켓에서 읽은 감정만 `CARTESIA_TTS` 서비스 바인딩의 `X-RS-Emotion` 헤더로 전달한다. 비공개 음성 Worker가 다음 표로 Sonic 3.6의 `generation_config`를 만든다. 볼륨이 비어 있으면 필드를 보내지 않는다.

| 티켓 감정 | emotion | speed | volume |
|---|---|---:|---:|
| suspicious | mysterious | 0.78 | |
| calm, pleased | mysterious | 0.82 | |
| threatening, furious | angry | 0.90 | 1.15 |
| mocking | sarcastic | 0.85 | |

- `anxious`는 현재 장부에서 발행하지 않는다. 감정 헤더가 없는 기존 단독 요청에는 연기 지시를 추가하지 않는다.
- KV는 `boss-wave-en-v2`, Cache API는 `/.rs-private/en-v2/`를 쓴다. 두 캐시 모두 배역 버전·보스·영문·원래 티켓 감정을 구분한다. 같은 프리셋을 쓰는 두 감정도 별도 저장한다. 연기 지시가 바뀌면 두 캐시의 버전을 함께 올린다.
- **먼저 `riggedscale-english`, 다음에 `riggedscale-voice`를 배포한다.** 게임 Worker가 요청한 감정과 음성 Worker가 응답한 내부 헤더가 다르면 WAV를 버리고 기존 판정과 자막을 유지한다. Unity 배역 버전과 시크릿은 그대로 쓴다.
- `POST /tts`를 직접 호출하는 것만으로는 담판의 말투를 검증할 수 없다. 게임에서 담판을 시작해 응답의 감정을 확인하고 같은 티켓으로 영어 WAV를 한 번 받는다. 기존의 4초 재생 한도와 담판 시작 후 2.5초 제한도 확인한다.

## 3. 첫 클릭과 음성 검수

지정한 다섯 배역의 [영어 녹음 124개 제작 및 설치](../../../Voice/COMON-English.md)를 지원한다. 첫 대사와 나머지 대사를 함께 받을 때는 `pack-boss.mjs`를 쓴다. 심사용 검사 `RIGGEDSCALE_VOICE_REQUIRED=1`에서는 첫 대사가 비어 있거나 유효한 발음 신호가 없으면 빌드를 중단한다. 단독 설치 방법은 아래와 같다.

네트워크 합성 시간은 변동한다. Unity가 문을 열기 전에 기존 `paper_slide` 효과음과 승인된 영어 도입부를 미리 불러온다. 첫 거래에서 입장 클릭과 같은 프레임에 자막과 재생을 요청한다. 소리 끄기와 일시정지 규칙을 지키고, 카운트다운에 긴 대사를 이어 틀지 않는다.

나비에게 전달할 `opening.json`의 `lender_intro_first` 대사는 기존 212줄 대사표에서 가져왔다. 한국어 자막은 “금 두 덩이에 이 킬로. 자네 손이 떨리는데, 내가 종을 쳐 줄까?”다. 승인된 영어 WAV를 받은 후 프로젝트 루트에서 오프라인으로 설치한다. 24 kHz 모노 16비트 PCM, 10초 이내, 첫 100 ms 안에 소리가 나는 파일을 사용한다. 도구가 발화자와 대사 일치를 판별할 수 없으므로 원본을 직접 듣고 확인한다.

```sh
node tools/voice-worker/english/pack-opening.mjs --install-approved /private/lender_intro_first.wav
node tools/voice-worker/english/pack-opening.mjs --check
```

검사된 `Assets/RiggedScale/Resources/EnglishOpening/lender_intro_first.bytes`는 버전 관리에서 제외된다. 심사판 빌드 전에 설치하고 일반판과 리허설을 만들기 전에는 제거한다. 빌드 후 데스크톱에만 설치할 때는 같은 파일을 `StreamingAssets/EnglishOpening/`에 둔다. 내장 파일이 우선한다. 녹음이 없거나 손상된 경우 **영어 대사 없이 효과음과 자막**으로 진행한다. 이 저장소에는 임시 음성을 넣지 않는다.

Unity 연결용 공개 설정 생성 예시다. 예약 도메인과 빌드명을 실제 승인된 값으로 바꾼다. 결과는 주소, 빌드명, 공개 배역 해시 세 항목뿐이다.

```sh
mkdir -p Voice/private/comon-config
node tools/voice-worker/english/config.mjs https://game.invalid/v1/boss review-en > Voice/private/comon-config/BossTalk.json
```

`BossTalk.json`을 `Assets/RiggedScale/Resources/`에 넣고 출품판을 만든다. 최종 확인은 네트워크를 끈 첫 입장, 복구 후 새 담판, 한국어 자막과 영어 발화 일치, 판정 반영, 다시 듣기, 음소거 순으로 한다. 실제 합성은 사용량을 소모할 수 있다. 제출 증거는 `docs/07-comon-dialogue.md`의 녹음·검토 절차로 확보한다.

## 4. 로컬 검사와 운영 한계

다음 명령은 Unity 프로젝트 루트 기준이다. 모의 공급자와 로컬 workerd를 사용하며 외부 합성 요청은 없다. 마지막 검사는 15분 10초 동안 요청을 보내지 않는다.

```sh
npm ci --prefix tools/voice-worker --ignore-scripts --no-audit --no-fund
npm run test:voice --prefix tools/voice-worker
npm run test:idle --prefix tools/voice-worker
```

- 성공한 WAV만 캐시한다. 게임 Worker의 KV 보관 기간은 30일이다. 음성 Worker는 배역 버전·보스·영문·티켓 감정의 해시로 위치별 Cache API에 최대 24시간 저장한다. 캐시는 조기 삭제될 수 있다. `X-RS-Cache`가 `hit` 또는 `miss`로 표시된다. 대시보드 미리보기에서는 실제 캐시 동작을 확인할 수 없다.
- 게임 Worker는 담판 시작 후 2.5초와 내부 호출 시작 후 2.1초 중 먼저 도달하는 만료 시각을 계산한다. 비공개 서비스 바인딩의 `X-RS-Deadline-Ms`는 이 시각을 유닉스 밀리초로 전달한다. 플레이어가 보낸 헤더는 사용하지 않는다. Cartesia에도 이 헤더를 전송하지 않는다. 기존 `POST /tts` 형식과 직접 호출의 2.3초 상한은 유지된다.
- 음성 Worker는 캐시 조회가 끝나는 즉시 처리한다. 조회 대기는 기본 200ms까지다. 같은 실행 인스턴스에서 WAV 저장이나 읽기에 성공한 최근 32건은 해시와 만료 시각만 기억한다. 합성에 800ms를 남길 수 있을 때만 첫 조회는 최대 500ms, 최근 성공한 대사는 최대 1초까지 기다린다. 다시 시작하면 이 기록은 사라지며 매번 캐시에서 WAV를 읽고 검증한다.
- 만료되었거나 연결 종료가 감지된 요청은 합성을 새로 시작하지 않는다. 이미 시작한 호출은 제공자 측에서 사용량을 차감할 수 있다. 300ms 적중과 800ms 미적중은 실제 심사 기기에서 확인할 목표다.
- 한 실행 인스턴스에서 동시 합성 2개, 60초 동안 최대 12개로 제한한다. `TTS_LIMIT`은 위치별 추가 제한이다. 전역 사용량 관리는 기존 담판 Worker의 장부가 담당한다. KV 미적중 시 음성 Worker의 캐시 적중 여부와 무관하게 보수적으로 문자 수를 예약한다.
- Workers Free의 일 100,000건은 계정 한도다. HTTP 요청당 CPU 제한 10 ms와 외부 응답 대기 시간은 구분한다. Cloudflare의 무료 범위와 Cartesia·Gemini 사용료는 별개다. 로컬 지연값을 실서비스 속도로 해석하지 않는다.

[Cloudflare Secrets](https://developers.cloudflare.com/workers/configuration/secrets/) · [Service bindings](https://developers.cloudflare.com/workers/runtime-apis/bindings/service-bindings/) · [Cache API](https://developers.cloudflare.com/workers/runtime-apis/cache/) · [Workers 한도](https://developers.cloudflare.com/workers/platform/limits/) · [Cartesia Bytes](https://docs.cartesia.ai/api-reference/tts/bytes)

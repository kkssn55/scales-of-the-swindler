# 실시간 반응 프록시

**컴온판 영어 음성**은 [영어 서버 실행법](english/README.md)과 [담판 Worker](BOSS.md)를 따른다. 아래 한국어 숫자 반응 문서는 이전 도구용이며 영어 전용 환경에서는 비활성이다.

[컴온 담판](../../docs/07-comon-dialogue.md)과 [보스 판단 엔드포인트 및 한도](BOSS.md)를 먼저 확인한다. 아래 내용은 독립된 숫자 반응 전용 규격이다. 컴온 심사판은 `BossTalk.json`을 사용하고 본편에는 실시간 경로를 넣지 않는다.

이 디렉터리에는 단독 영어 서버와 로컬 검사가 가능한 Cloudflare Workers 소스, 꺼진 예제 설정이 있다. 파일 음성과 자막은 이 서비스에 의존하지 않는다. 계정 가입, 실제 호스팅, 도메인 등록과 유료 서비스 연결은 이 프로젝트 도구의 기능에 포함하지 않는다.

## 계약

게임이 확인하는 설정은 `VoiceLive.json`의 HTTPS 주소와 빌드 식별자, 구성·배역·템플릿 해시 세 개다. 파일을 손으로 편집하면 형식 검사를 통과하지 못할 수 있다. 배역 불일치나 설정 누락은 실시간 기능만 끈다. 실시간은 사용자가 직접 켜야 한다.

- `POST /v1/voice`의 Content-Type은 `application/json`이다. 예시는 아래와 같다.
- 본문은 템플릿 ID와 그 규칙에 속하는 정수만 받는다. JSON은 UTF-8, 최대 384바이트다. 추가 키, 중복 키, 문자열 숫자, 범위를 벗어난 값과 플레이어 문장은 거절한다.
- 헤더 `X-RS-Language`, `X-RS-Build`, `X-RS-Platform`, `X-RS-Revision`, `X-RS-Device`를 검증한다. WebGL은 허용한 HTTPS Origin도 있어야 한다. 설치 번호는 첫 요청 때 만든 무작위 128비트 값이다. 외부 실명·장치 일련번호·채팅·원고·녹음·저장 파일을 보내지 않는다.
- 응답은 `application/octet-stream`, 리틀엔디언 부호 있는 16비트 PCM, 24 kHz 모노다. 헤더 `X-RS-Cache`는 `hit` 또는 `miss`이고 `X-RS-Revision`은 요청과 같아야 한다. 무음, 홀수 바이트, 10초 초과, 잘못된 형식을 거부한다. 공급자 오류 내용은 클라이언트에 전달하지 않는다.

```json
{"template_id":"boss1_judge_success_amount","params":{"amount":220,"debt":1000}}
```

[원본 17개 템플릿](../../Voice/reactions.json)에서 양쪽의 허용 목록을 생성한다. 위 요청은 고리대금업자의 “거래값 220골드. 빚은 아직 1000골드야.”로 조립된다. 수치는 추정값을 쓰지 않는다. 판정에서 의심, 되감기, 악마의 복합 속임수, 일반 거래값 순으로 해당하는 문장 하나를 고른다. 각 막 마지막 거래는 정산용으로 남긴다. 실패, 반격, 결말과 한탕에는 기존 파일을 유지한다. 거래당 최대 한 번만 시도한다. 되감기가 가능한 동안과 카운트다운, 정비 중에는 요청하지 않는다.

## 승인 후에만 쓰는 설정

1. [음성 팩 절차](../../Voice/README.md)로 파일과 화자를 먼저 확정한다. 실제 호스팅이 승인되지 않았거나 기존 Cloudflare 계정·비공개 KV·SQLite Durable Objects를 쓸 수 없으면 이 단계는 건너뛴다. Cartesia의 초과 사용이 꺼져 있는지 계정 관리자가 직접 확인한다. 확인 전에는 `LIVE_ENABLED`와 `OVERAGE_DISABLED`를 모두 0으로 둔다.
2. 아래 예시는 연결되지 않는 예약 도메인을 쓴다. 승인한 모델과 호스트, 허용한 빌드명을 이용해 비공개 출력에 두 파일을 생성한다.
3. 서버의 `VOICE_PROFILE`에는 `worker-profile.json`의 JSON을 그대로 등록한다. `CARTESIA_API_KEY`는 기존 서버의 시크릿 바인딩에서만 관리한다. 이러한 값은 저장소, 앱, 일반 로그, 채팅, 웹 호스팅 파일과 배포 설명에 넣지 않는다. 키를 요구하거나 파일로 생성하는 명령도 없다.
4. 예제 TOML은 배포되지 않으며 주소를 열지 않는다. 기존 승인된 환경에만 `VOICE_KV`, `VOICE_LIMIT`(SQLite), 허용 빌드·플랫폼·웹 Origin과 월 상한을 설정한다. 예제의 빌드와 Origin 허용 목록은 비어 있다. 토큰, 설치 번호, IP와 요청 본문을 기록하지 않도록 운영 로그도 확인한다. 서버가 요청하는 외부 주소는 `https://api.cartesia.ai/tts/bytes` 하나이며 리디렉션을 따르지 않는다.
5. 온라인 시험 빌드에만 생성한 `VoiceLive.json`을 그대로 `Assets/RiggedScale/Resources/VoiceLive.json`으로 복사한다. 데스크톱 사후 설치라면 승인된 `StreamingAssets/Voice`와 같은 수준에 둔다. 프로필을 바꾸면 팩과 캐시 버전도 함께 확인한다.

```sh
python3 tools/voice.py live-config --cast Voice/private/cast.json --model sonic-3 --endpoint https://voice.invalid/v1/voice --build preview-01 --out Voice/private/live01
```

## 지연, 과금, 개인정보와 장애

- 수치 자막은 디스크 조회와 네트워크 요청보다 먼저 적용한다. 캐시 적중 시 300ms, 미적중 시 800ms 이내 재생 시작이 목표다. `-rs-voice-log`의 `caption-…`과 `start-local`, `start-edge`, `start-origin`을 구분한다. 목표는 실제 재생까지의 시간이다. 로컬 모의 서버만으로 운영 지연을 보장할 수 없다.
- 2.5초를 넘긴 응답은 같은 장면이 유효할 때 캐시에만 저장한다. 8초 제한, 장면 이탈, 끄기, 중단 시 재생하지 않는다. 이른 실패는 대응하는 파일 자막과 파일 음성으로 돌아간다. 늦은 실패는 이미 표시한 자막을 유지한다. 오류 직후 60초간 새 외부 요청을 쉬고 기존 캐시는 이용할 수 있다.
- 로컬 캐시는 `persistentDataPath/VoiceCacheKo1`에 최대 32개, 항목당 480,000바이트 이하의 PCM과 체크섬을 둔다. 읽기 실패·손상은 캐시 미스로 처리한다. WebGL의 브라우저 저장 제약은 별도로 점검한다. KV에는 30일 TTL을 둔다. KV 쓰기가 실패해도 해당 응답은 보낸다. KV 읽기나 예산 서비스가 실패하면 새 합성을 막는다.
- KV의 키는 모델, API 버전, 화자·속도·감정, 템플릿과 숫자에 의해 정해진다. 기기와 IP를 키에 넣지 않는다. KV는 지점 간 전파 지연이 있으므로 동시 미스에 중복 생성이 있을 수 있다. 예산을 승인받은 생성만 시작한다.
- 하나의 SQLite Durable Object에서 계정 단위로 UTC 고정 구간을 검사한다. IP 해시당 분당 20회, 설치 번호 해시당 하루 200회, 월 생성 1~1,000,000자 범위다. IP와 설치 번호 제한은 캐시 조회에도 적용한다. 한도를 넘는 생성은 429다. 월 한도는 이미 받은 음성 재사용을 막지 않는다. 전송 전에 문자 수를 원자적으로 예약하고, 결과가 불명확해도 환급하지 않는다. 만료된 카운터는 이후 요청에서 정리한다.
- 설치 번호는 로그인 인증 수단이 아니다. 재설치나 변조 가능성이 있다. 서버의 채널별 한도는 실제 서비스의 크레딧 과금과 다른 단위일 수 있다. 다른 앱·나비의 생성 비용은 이 서버의 한도에 포함되지 않는다. 서비스의 초과 사용 차단과 사용량 모니터링도 필요하다.

## 외부 호출 없는 검증

저장소 루트에서 Node.js 24와 Python을 사용한다. 단위 검사에는 추가 노드 패키지가 필요 없다. 로컬 workerd 통합 검사는 별도 도구 디렉터리에 설치한 Miniflare 4를 사용한다. 검증에 사용한 버전은 `4.20260730.0`이다. 외부 공급자는 메모리 안의 응답으로 대체한다.

```sh
python3 tools/voice.py check
node --test tools/voice-worker/test/*.test.mjs
NODE_PATH=/path/to/local/node_modules node tools/voice-worker/test/emulator.mjs
```

규격 참고 자료는 [Cartesia의 Bytes API](https://docs.cartesia.ai/api-reference/tts/bytes), [Workers KV](https://developers.cloudflare.com/kv/)와 [Durable Objects의 SQLite 저장소](https://developers.cloudflare.com/durable-objects/api/sqlite-storage-api/)다. 실제 계정의 모델 지원, 발음·표현 파라미터와 서비스 한도는 연결 시점에 다시 확인한다.

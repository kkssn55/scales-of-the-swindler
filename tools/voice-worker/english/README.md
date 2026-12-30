# 사기꾼의 저울 · 실시간 영어 보스 음성

한 줄의 영어 대사를 Cartesia Sonic 3.6으로 합성해 WAV로 돌려준다. 한국어 자막은 게임에 남는다. 마이크, 브라우저 SDK, Gemini 계정 없이도 단독 프록시를 실행할 수 있다.

## 단독 서버 시작

Node.js 22 이상을 사용한다. 검증에는 Node.js 24를 썼다. 패키지 설치는 필요 없다. 저장소에서는 `tools/voice-worker`로 이동한다. 별도 ZIP에서는 압축을 푼 뒤 `english`와 `src` 폴더가 보이는 위치에서 실행한다.

1. 서버 운영 환경의 비밀 변수 **CARTESIA_API_KEY**를 서버 프로세스에만 제공한다. 게임, 실행 인자, 저장소, 로그, 채팅에는 넣지 않는다. 이 프로그램은 환경 파일을 읽지 않는다.
2. 첫 번째 터미널에서 서버를 시작한다.

```sh
node english/server.mjs
```

3. 다른 터미널에서 준비 상태를 확인한다. 이 요청은 Cartesia를 호출하지 않는다. 설정이 있으면 200, 없으면 503이다. 200은 키의 유효성이나 잔액까지 검증하지 않는다.

```sh
curl -i http://127.0.0.1:8787/healthz
```

4. 다음 요청은 **실제 합성 사용량이 발생할 수 있다**. 사용이 승인된 서버에서만 실행한다. 결과는 현재 폴더에 저장된다. Windows PowerShell에서는 `curl.exe`를 사용한다.

```sh
curl --fail --silent --show-error http://127.0.0.1:8787/v1/boss/voice \
  -H 'Content-Type: application/json' \
  --data '{"boss":"lender","text":"Your gold is light. Try again."}' \
  --output lender.wav
```

Windows PowerShell에서 따옴표 변환을 피하려면 다음 명령을 대신 쓸 수 있다.

```powershell
$body = @{boss="lender"; text="Your gold is light. Try again."} | ConvertTo-Json -Compress
Invoke-WebRequest -Uri http://127.0.0.1:8787/v1/boss/voice -Method Post -ContentType application/json -Body $body -OutFile lender.wav
```

서버를 중지하려면 Ctrl+C를 누른다. 기본 포트는 8787이며 서버 환경 변수 `PORT`로 변경할 수 있다. 이 실행 파일은 `127.0.0.1`에만 바인딩한다. 비공개 개발 환경의 HTTP 테스트용이다. 사용자 기기에 서버와 키를 같이 배포하거나, 포트를 인터넷에 직접 노출하지 않는다.

## HTTP 형식

- `POST /v1/boss/voice`와 단독 서버의 단축 경로 `POST /tts`를 지원한다. 요청은 UTF-8 JSON 1,024바이트 이하이며 필드는 `boss`와 `text` 두 개다. 추가 필드, 중복 필드, 미등록 배역을 거절한다.
- `text`는 양 끝 공백 없이 최대 160자다. 영문자 한 글자 이상, 숫자와 일반 문장부호를 허용하며 한글·제어문자·마크업은 거절한다. 이 검사는 문자 집합을 제한한다. 영어 번역이나 자연어 감별 기능은 없다.
- 성공하면 `200 audio/wav`로 24,000 Hz, 16비트 정수 PCM, 단일 채널, 44바이트 표준 헤더가 붙은 WAV를 반환한다. 응답의 `X-RS-Revision`은 공개 배역 해시다. 클라이언트에서 Base64 변환이나 인증 헤더가 필요 없다.
- [Cartesia Bytes API](https://docs.cartesia.ai/api-reference/tts/bytes)에 `sonic-3.6`, `en`, 지정한 성우 ID와 WAV 형식만 요청한다. API 버전은 `2026-08-14`로 고정했다. 외부 주소·인증·모델을 요청 본문으로 바꿀 수 없다.

| boss | 배역 | voice_id |
| --- | --- | --- |
| lender | 고리대금업자 | b24f41fd-00a3-4cd8-992a-a0c9f13f3ef1 |
| appraiser | 맹인 감정사 | aa2cafe9-97ba-4052-ac3c-875000f95212 |
| captain | 밀수선장 | 55f006ff-520f-4413-8c01-b37d4555b194 |
| zealot | 광신도 | 630ed21c-2c5c-41cf-9d82-10a7fd668370 |
| devil | 악마 | 5ee9feff-1265-424a-9d7f-8e4d431a12c7 |

| 응답 코드 | 의미 |
| --- | --- |
| 400, 413, 415 | 요청 형식, 대사·배역, 용량 또는 미디어 유형 확인 |
| 403, 404, 405 | 호스트·출처·클라이언트 인증 헤더, 주소 또는 메서드 확인 |
| 429 | 로컬 한도 또는 제공자 제한. 자동 재요청 없음 |
| 502 | 합성 거부, 네트워크 오류, 리디렉션, 잘못된 오디오 형식 |
| 503 | 서버 키 설정 누락 |
| 504 | 제공자 응답 본문까지 2.3초 초과 |

서버는 같은 배역과 문장의 동시 요청을 하나로 합친다. 새 합성은 동시 2개, 60초당 12개로 제한한다. 길이 20초 이하로 확인된 성공 WAV만 메모리에 10분간 최대 16개 보관한다. `X-RS-Cache`는 최초 합성 `miss`, 캐시 재생 `hit`, 진행 중인 요청 공유 `shared`를 구분한다. 서버를 재시작하면 캐시와 호출 횟수가 초기화된다. 로컬 한도는 계정의 결제 제한을 대체하지 않는다.

## 키 없이 검사

```sh
node --test english/server.test.mjs
```

로컬 HTTP로 다섯 배역, 요청·WAV 형식, 키 미설정, 호출 제한, 캐시, 시간 초과와 응답 오류를 검사한다. 외부 연결을 모의 처리하며 실제 음성이나 자격 증명은 사용하지 않는다.

## Unity 공모전판

실제 심사판은 기존 비공개 HTTPS Worker를 사용한다. 단독 서버는 담판이나 인증을 처리하지 않는다. Worker는 동일한 합성 코드를 공유하며 승인된 한 문장에만 일회용 요청을 허용한다.

1. `POST /v1/boss/talk`가 거래 판정과 한국어 자막 `line_ko`를 돌려준다. 영어 재생이 가능하면 같은 의미의 `line_en`과 `X-RS-Cue`를 함께 준다.
2. Unity는 한국어 자막과 거래 조건을 즉시 표시한다. 영어 대사만 `{"boss":"lender","text":"..."}` 형태로 `POST /v1/boss/voice`에 전송한다. 이때 기존 기기·빌드·플랫폼·배역 버전 헤더와 `X-RS-Language: en`, 일회용 `X-RS-Cue`가 필요하다. 짧은 영어 대사는 최대 9단어, 60자, 재생 4초 이내다.
3. 음소거, 불일치, 응답 오류, 담판 시작 후 2.5초 초과 시 자막과 판정을 유지한다. 다시 듣기는 새 합성을 요청하지 않는다. 로컬의 한국어 음성 팩은 공모전판에서 재생하지 않는다.

승인된 Worker 주소용 공개 설정 파일을 만들 때는 다음 형식을 쓴다. 예약 도메인 예시는 실제 제출용으로 사용할 수 없다. 단독 서버에 이 설정은 필요 없다.

```sh
node english/server.mjs --config https://game.invalid/v1/boss review-en > BossTalk.json
```

출력은 주소, 빌드 이름, 공개 배역 버전 해시 세 필드만 포함한다. 전체 저장소의 `docs/07-comon-dialogue.md`와 `tools/voice-worker/BOSS.md`에서 Unity 설정 및 제출 전 검수를 확인할 수 있다.

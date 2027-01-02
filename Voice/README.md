# 자막 원본과 이전 한국어 녹음 검사

**현재 녹음 주문**은 [보스 다섯 명의 영어 대사 124개](COMON-English.md)다. 게임에서는 영어로 말하고 한국어 자막을 띄운다. [컴온판 담판](../tools/voice-worker/english/README.md)도 같다. 아래의 한국어 음성 절차는 이전 파일을 확인할 때만 쓴다. 배포본에 넣지 않는다.

종을 치면 저울은 3초 동안 움직인다. `VoiceDirector`는 바늘과 손님의 손을 보고 말할 차례를 고른다. 목소리가 늦어도 시계는 계속 간다. `VoiceLine.Caption`이 ‘씨 일’을 ‘C1’로, ‘이 킬로’를 ‘2kg’으로 표기한다. 판정과 되감기 시점은 그대로다.

## 이전 자료를 다시 검사할 때

[`lines.tsv`](lines.tsv)는 9명이 쓰는 **212줄**이다. 원문 4,536자에 공백과 문장부호를 포함했다. 등장 30줄, 판정 40줄, 검사 20줄, 감찰관 12줄, 상인 둘이 16줄, 안내 30줄, 정산·결말 24줄, 감탄사 40줄이다. [배역표](speakers.json)에서 각 줄의 화자를 확인한다. 버튼과 숫자 템플릿은 녹음에서 뺀다.

1. 저장소 루트에서 `python3 tools/voice.py review --out Voice/private/review01`을 실행한다. Python 3.10 이상을 권장한다. 결과 폴더는 새로 만든다.
2. `Audition-18.csv`에 화자마다 긴 문장과 감탄사가 하나씩 들어 있다. 나비가 후보 A와 B를 따로 생성한다. 두 후보 모두 아래의 동일한 경로 규칙을 쓴다. 어미와 받침, 금액 읽기, 속삭일 때의 자음, 짧은 외침의 길이를 확인한다.
3. `Listening-Room.html`을 브라우저로 열고 A와 B 각각의 `ko` 폴더를 선택한다. 파일은 브라우저 안에서만 재생한다. 후보의 두 줄을 끝까지 들은 후 냥펭이 화자별로 결정한다. 재녹음 표시와 선택 내역은 창을 닫거나 폴더를 바꾸기 전에 검수표로 저장한다. 브라우저에서 Vorbis를 못 읽는 경우 WAV로 비교한다. 검수표에는 음성 파일과 화자 ID가 없다.
4. 나비가 최종 화자 9명의 `voice_id`와 실제 `speed`, 필요한 `emotion`만 **비공개 사본** `Voice/private/cast.json`에 기입한다. 같은 화자는 파일과 실시간 양쪽에서 같은 프로필을 쓴다. 승인한 Sonic 모델과 사용 조건도 관리한다. 이 파일은 계정 인증정보를 받지 않는다.
5. 나비가 `Lines-212.csv` 전체의 `text`만 읽는다. 샘플 18줄이 포함되어 있다. 대사 변경은 원고 한 곳에서 하고 `python3 tools/voice.py generate`로 자막과 템플릿을 다시 생성한다. 수정 시 발주본도 함께 교체한다.

### 이전 요청 형식을 재현할 때

다음은 모델을 `sonic-3`로 확정한 경우의 예이다. 로컬 JSONL에 개별 요청 본문과 저장할 이름, 시간 제한을 적는다. 이 명령은 통신이나 음성 생성을 하지 않는다. 합성은 나비가 맡는다. 모델과 실제 계정에서 허용하는 파라미터는 생성 전에 확인한다.

```sh
python3 tools/voice.py batch --audition --cast Voice/private/candidate-A.json --model sonic-3 --out Voice/private/take-A
python3 tools/voice.py batch --cast Voice/private/cast.json --model sonic-3 --out Voice/private/full01
```

- `navi.jsonl` 각 행의 `body`가 한 건이다. `file`은 WAV 반환 경로다. 속도 기본값은 출력물이 자연스러운지 들어 보고 확정한다.
- 예시 파일명은 `ko/lender/lender_intro_first.wav` 또는 `ko/lender/lender_intro_first.ogg`다. 확장자를 제외한 대소문자와 경로가 정확히 맞아야 한다. PCM WAV나 OGG Vorbis 한 형식으로 보낸다. 모노 24 kHz 이상 PCM WAV를 권장한다.
- 앞뒤 무음 포함 감탄사는 1,000ms 이내, 종 직후 별도 검사 단계 대사는 780ms 이내다. 일반 문장은 최대 20초다. 길면 다시 읽는다. 도구는 단어를 자르거나 속도를 바꾸지 않는다.
- 음원과 매핑은 각각 비공개로 전달한다. 저장소에 원본·실제 ID·개인 키·검수표·배포 설정을 커밋하지 않는다.

## 한국어 파일 검사용 로컬 빌드

`ffmpeg`, `ffprobe`와 libvorbis가 필요하다. Unity를 닫고 나비가 전달한 `ko` 폴더를 `Voice/private/take01/` 아래에 푼다. 아래 명령에서 `--source`는 `ko`의 부모다. 승인 전, 누락, 중복 녹음, 잘못된 폴더, 링크, 디코딩 오류, 무음 및 길이 위반을 통과시키지 않는다.

```sh
python3 tools/voice.py check
python3 tools/voice.py pack --source Voice/private/take01 --cast Voice/private/cast.json --out Assets/RiggedScale/Resources/Voice
python3 tools/voice.py verify --cast Voice/private/cast.json
```

기존 디렉터리를 덮어쓰지 않는다. 교체할 때는 `Voice/private/new01` 등 새 출력에 만들고 `verify --source Voice/private/new01 --cast Voice/private/cast.json`으로 먼저 확인한다. 합격한 디렉터리만 `Assets/RiggedScale/Resources/Voice`에 놓는다. Unity가 열려 있을 때는 작업 중간 파일을 넣지 않는다. 24 kHz 모노 Vorbis는 기존 압축 패킷을 유지하고 메타데이터를 제거한다. 그 밖의 승인된 원본은 24 kHz 모노 OGG로 변환한다. 매니페스트에 원본과 결과의 SHA-256, 길이, 피크, 화자 설정과 대사표의 해시를 기록한다.

- 한국어 녹음 팩 전용 검사는 Unity 편집기의 **Rigged Scale → Verify Korean voice pack**을 쓴다. 이 절차는 컴온판에 사용하지 않는다.
- 컴온 심사판은 [영어 음성 설정](../docs/07-comon-dialogue.md)과 한국어 자막을 사용한다. `VoiceLive.json`과 이전 파일 팩은 제외한다. `RIGGEDSCALE_VOICE_REQUIRED=1`로 영어 프로필과 사설 배포 주소를 검사한다.
- 비공개 데스크톱 빌드는 내장 팩이 없는 경우에만 `<게임명>_Data/StreamingAssets/Voice/manifest.json`과 그 옆 `ko/`를 읽을 수 있다. 플레이어를 종료하고 검증된 디렉터리를 통째로 설치한다. WebGL·모바일과 제출용 원본은 Resources로 재빌드한다.
- `--qa` 출력은 Assets 밖에 둔다. 별도 `RIGGEDSCALE_VOICE_QA` 정의를 사용한 사내 플레이어에서만 시험 팩을 허용한다. 해당 정의와 시험 음원은 출품물에 넣지 않는다.
- 창 전환, 일시정지, 재생·되감기·장부 전환 시 이전 음성이 끼어들지 않는지 확인한다. 설정의 **대사 음성**에서 0·25·50·75·100%, 목소리 끔, 실시간 끔을 확인한다. 전체 소리와 별개로 대사 자막은 남는다.

## 검사할 재생 시점

| 구간 | 음성과 자막 |
|---|---|
| 입장과 배치 | 등장 원고를 즉시 표시한다. 배치 초반에 마칠 수 있고 유효하지 않은 배치 안내는 다음 동작에서 취소한다. |
| 검사와 3초 | 검사 단계에는 780ms 이하 검사음만, 실제 3초에는 1초 이내 감탄사만 재생한다. 되감기 중에는 둘 다 차단한다. |
| 판정과 정비 | 판정·의심·반격에 따라 화자를 고른다. 확정된 판정은 전리품 화면 초반까지 이어질 수 있다. 상점·수색·다음 거래 진입 시 이전 문장을 정리한다. |
| 정산과 결말 | 연체, 채무불이행, 체포, 상환, 진엔딩과 한탕의 결과를 구분한다. 패배 연출과 진엔딩 폭발 구간을 침범하지 않는다. |

음성은 전용 AudioSource로 재생하며 일반 효과음과 배경 채널을 부드럽게 줄인다. 심박·되감기 채널과 기존 저역통과 필터는 독립적으로 유지한다. 자막은 입력 영역을 만들지 않는다. 로딩이 끝난 뒤에도 `LateUpdate`에서 현재 상태와 대사 번호를 확인하므로 종을 누른 프레임에 끝난 이전 요청이 끼어들지 않는다.

결말이 확정되면 기존처럼 5.5초 후에 자동으로 분기표를 연다. 이때 결말 음성이 재생 중이면 끝까지 듣도록 기다리며, 장치가 응답하지 않아도 26초 이내에 분기표를 연다. 플레이어가 직접 여는 분기표와 재도전은 기다리지 않는다. 수치 반응이 실패해 파일로 바꿀 때도 최초 2.5초 안에 재생을 시작할 수 있어야 한다. 대체 파일이 늦으면 수치 자막을 유지한다.

## 숫자 대사의 이전 형식 확인

[실시간 반응 관리자 안내](../tools/voice-worker/README.md)에 프록시 준비, 요청 계약, 로컬 검증과 비용 차단 규칙을 정리했다. `reactions.json`의 숫자 템플릿과 플레이어용 설정이 일치해야 한다. 일반 검사는 다음과 같다.

```sh
python3 tools/voice.py check
python3 tools/test_voice.py -v
node --test tools/voice-worker/test/*.test.mjs
dotnet test tests/RiggedScale.Core.Tests -c Release
```

### 실제 플레이 로그와 화면 검수

컴온 심사판은 [영어 녹음과 오프라인 완주 검사](COMON-English.md#오프라인-완주-검사)를 사용한다. 아래 `--jury`는 이전 한국어 팩을 확인하는 옵션이다. 영어판 검수에는 `tools/check_english_offline.py`를 쓴다.

기존 한국어판 실행 파일에 `-rs-voice-log -rs-observe -logFile voice-run.log`를 추가하고 매번 다른 로그 파일을 쓴다. 한국어 전체 녹음은 `python3 tools/check_voice_play.py voice-run.log --jury --csv trade-voices.csv`로 대조한다. 개발용 파일 시험은 `--jury` 대신 `--full`로, 한 장면 점검은 두 옵션 없이 실행한다. 숫자 반응을 켠 시험은 `--jury`와 분리한다. 자막을 띄운 뒤 재생을 취소한 항목은 CSV에 재생 프레임이 비어 있다. 로그 검사는 앱의 판단을 검증한다. 별도의 네트워크 차단과 실제 출력 녹화도 필요하다.

**20거래 전부 성사하는 검수 경로**는 첫 회차 기본 시드에서 쓴다. [기본 경로](../tools/WebQA/plans/path1.txt)의 `18 Bell`까지 실행한 뒤 [새 결말 경로](../tools/WebQA/plans/voice-finish.txt)로 잇는다. 매번 종을 치고 바로 시선을 돌린다. 18·19번째 보상은 의심 완화를 고른다. 이 경로는 마지막 거래까지 종을 치므로 악마의 마지막 판정도 확인할 수 있다. 로그 검사에 `--sweep`을 더하면 20번의 성공과 각 거래의 담당 보스 등장·판정 음성 시작, 상환 결말을 요구한다. `--jury`는 별도의 내장 팩 검사이며 개발용 시험 음원에는 항상 실패해야 한다.

1. 깨끗한 프로필의 심사 빌드를 네트워크 차단 상태에서 처음부터 실행한다. 전 구간에서 `-rs-voice-log`로 자막·재생 이벤트를 기록하고 실제 앱 소리도 별도로 녹음한다. `VOICE|pack|navi|resources`를 먼저 확인한다. `VOICE|play`는 AudioSource 시작 보고다. 스피커 출력과 발음은 녹화·청취로 대조한다.
2. 1막의 첫 배치, 뒷칸, 천을 들추는 검사, 3초 중 감탄사와 심박, 방어·되감기, 전리품·정비·수색을 확인한다. 5막 20거래와 엔딩까지 한 번 이상 완주한다. 오프라인으로는 `VOICE|live`가 없어야 한다.
3. 추가로 실시간 구성에서 캐시 유무, 지연, 끊김, 재접속과 끄기를 확인한다. 판정 확정 전이나 정비 화면에서 새 요청을 시작하지 않는다. 재생까지 걸린 시간과 Worker 처리 시간을 구분해서 측정한다.
4. 발음, 유사한 화자 구별, 음악·효과음과의 밸런스, 모바일 글자 크기와 WebGL 소리 재개를 실제 기기에서 확인한다. 5분 이내 영상에는 보스 첫 등장과 판정 반응을 모두 담는다.

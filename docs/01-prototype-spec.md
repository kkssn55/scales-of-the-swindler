# 사기꾼의 저울 1단계: 2주 프로토타입 명세서

2026-12-20

2주 안에 액트1 네 거래를 배치 → 3초 → 판정 → 정비 순서로 끝까지 돌려 보는 데 필요한 것만 정했다. 요청서의 고정 수치는 그대로 두었고, 비어 있던 값은 아래 표에 따로 모았다. 저울 수치와 거래별 기준 해는 3.3절의 식을 0.01초 간격으로 적분해 확인했고, Unity 실기 검증은 아직 하지 않았다.

## 새로 정한 값 (검토 필요)

요청서에 없어서 이 문서가 채운 값이다. 여기만 고치면 나머지 절은 수치만 바뀐다.

| 항목 | 정한 값 | 이유 |
| --- | --- | --- |
| 저울 형태 | 접시가 빔에 고정된 시소형 | 매달린 접시는 접시 안 어디에 놓아도 토크가 같아서 그리드 배치가 의미를 잃는다 |
| 수평 판정 | 도장이 닿는 2.5\~3.0초 내내 ±3° 이내. 그 전에 3°를 넘는 것은 허용, 10°에 닿으면 즉시 붕괴 | \[녹슨 축\]이 3° 초과를 전제로 하므로 중간 초과는 실패가 아니라고 읽었다. `judgeMode`로 3초 전체 판정으로 바꿀 수 있다 |
| 거래 모델 | 보스가 정품 추를 올리고, 플레이어는 요구 수량만큼 금괴를 보이게 올린다. 성사 시 금괴 1개당 110G, 올린 금괴는 보스가 가져간다 | 판정과 지급에 필요한 최소 모델 |
| 의심 | 0\~100% 누적, 100%면 적발로 런 종료 | 고정 수치 +40, +25, +15를 담을 그릇 |
| 가짜 금괴 | 틀 0.40 kg, 신고 무게 1.00 kg, 속 1칸 | \[속 파내기\]와 합성을 한 구조로 구현 |
| 수리 | 내구도를 최대치로 복구, 흔적 +1 | 요청서에 복구량이 없다 |
| 쥐 폭주 | 0.5초마다 1칸 이동 | 요청서에는 얼음·자석 폭주만 있다 |
| 백열등 효과 | 얼음 녹는 속도 3배 | 요청서에 수치가 없다 |
| 태그 집계 | 저울에 올린 것만 센다. 빈 금괴 틀은 태그 없음, 속을 채운 금괴만 \[속 파내기\] | 빈 틀까지 세면 매 거래 Lv.1이 걸린다 |
| Lv.2 발동 시점 | 3회째 사용한 거래의 다음 거래부터 액트 끝까지 | 보스가 본 뒤에 대응한다 |
| 정비 사건 위치 | n번째 거래 직후 정비에 적용. R2 뒤 장물아비, R3 뒤 첩보 | 짝수R, 3R마다의 기준점 |
| 반올림 | G는 정수, 비용과 수수료는 올림 | 수리비 40%, 할인 50%에서 소수가 나온다 |

2단계에서 정해야 할 것은 두 가지다. 백열등은 \[얼음/열\]에만 의미가 있어서, 다른 태그가 Lv.2에 닿았을 때 고리대금업자가 무엇을 하는지가 비어 있다. 의심이 액트를 넘어 이월되는지도 정해지지 않았다.

## 1. 스코프와 테이블

프로토타입은 고리대금업자와의 네 거래, 소품 6종, 정비 3회, 액트 정산 화면까지다.

### 1.1 포함과 제외

| 포함 (2주) | 제외 (2단계 이후) |
| --- | --- |
| 액트1 네 거래, 고리대금업자 1명 (실루엣과 양손) | 보스 2\~5번, 액트 2\~5 |
| 소품 6종, 속 채우기 합성 3종 | 그 밖의 소품과 합성 |
| 내구도, 폭주, 파손, 수리, 흔적 | 현금→금괴 압축, 중도 상환 (수수료 10%) |
| 보스 학습 Lv.1, Lv.2 백열등 | 수색 예고, 손가락 절단, 금고 강탈 |
| 3×3 가방 (9칸, 15 kg), 현금의 칸 점유 | 직군 3종, 히든 보스, 진엔딩 |
| 라운드당 되감기 1회 | 세이브, 사운드, 연출 마감 |
| 액트 정산 화면 (복리 35%, 의무 상환 25%) | 연체 저주의 실제 적용. \[녹슨 축\]과 \[떨리는 손\]은 디버그 토글로만 넣는다 |

### 1.2 저울 치수

| 항목 | 값 |
| --- | --- |
| 좌표 | 피벗이 원점, 힌지 축은 월드 Z (보스 방향), 빔은 X축 |
| 각도 부호 | θ가 양수면 플레이어 접시가 올라간다 (보스 쪽이 무겁다) |
| 빔 막대 | 길이 0.72 m, 2.0 kg |
| 접시 | 0.5 kg씩, 중심 x = −0.30 m (보스), +0.30 m (플레이어), 접시 면은 피벗보다 0.10 m 아래 |
| 격자 | 접시당 3×3칸, 칸 0.06 m, 2층, 층 높이 0.04 m |
| 열과 팔 길이 | A(안쪽) 0.24 m, B 0.30 m, C(바깥) 0.36 m |
| 행 | 1\~3, 1이 플레이어 쪽. 토크에는 영향이 없다 |
| 무게중심 높이 | 1층 −0.08 m, 2층 −0.04 m |
| 빈 저울 | 관성 0.186 kg·m², S\_y = −0.10 kg·m |
| 각도 한계 | 허용 ±3°, 붕괴 10°, 힌지 리밋 ±15° |
| 거동 | 주기 약 2.3초, 감쇠비 약 0.37. 2.5초 시점에는 정적 평형각의 ±9% 안으로 들어온다 |

행은 토크를 바꾸지 않지만 천의 2×2 범위, 쥐의 이동 경로, 금괴 가로 배치를 정한다. 금괴를 가로로 놓으면 두 열의 평균 팔 길이(0.27 또는 0.33 m)가 된다.

### 1.3 소품 6종

| 소품 | 분류·내구도 | 가격 | 무게 | 접시 점유 | 태그 | 3초 동안의 물리 | 폭주 (내구도 1) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 가짜 금괴 틀 | 일반·3 | 40G | 0.40 kg (신고 1.00 kg) | 1×2, 회전 가능, 금괴 위 2층 가능 | 없음. 속을 채우면 \[속 파내기\] | 일정. 속 아이템의 곡선을 따른다 | 없음 |
| 얼음 | 화학·2 | 25G | 0.60 kg | 1×1, 1층 | \[얼음/열\] | m(t) = 0.60 × (1 − 0.06t). 3초 뒤 0.492 kg | 2초에 전부 녹는다. m(t) = 0.60 × max(0, 1 − t/2) |
| 자석 | 일반·3 | 80G | 0.20 kg | 1×1, 1층 | \[자성\] | 아래로 당기는 힘 3.9 N (약 0.40 kg분). F = 3.9 × (1 − θ°/30), 0.5\~1.5배로 제한 | 30% 확률로 역극성. F = −3.9 N |
| 쥐 | 생물·2 | 45G | 0.30 kg | 1×1, 1층 | \[생물\] | 1.0초와 2.0초에 바라보는 열 방향으로 1칸 이동 (0.25초 보간). 막히면 정지 | 0.5초마다 1칸 |
| 납 | 일반·3 | 60G | 0.60 kg | 1×1, 1층 | 없음 | 일정 | 없음 |
| 천 | 일반·3 | 50G | 가방 0.05 kg, 저울 계산에서는 0 | 2×2 덮개, 칸 점유 없음 | \[은폐/천\] | 덮은 칸의 소품을 은폐한다. 천 위에는 아무것도 올릴 수 없다 | 없음 |

- 가방에서는 여섯 종 모두 1칸이다.
- 금괴와 현금 자루는 보여도 된다. 납, 얼음, 자석, 쥐가 천 밖에 있으면 노출이다.
- 금괴는 천 밖에 있어야 요구 수량으로 인정된다.
- 현금 자루도 접시에 1×1로 올릴 수 있다. 무게는 금액 ÷ 500 kg이고 (300G = 0.60 kg) 태그와 내구도가 없다.
- 쥐는 다음 칸이 접시 안의 빈칸이면 천 밖이어도 나간다. 나가면 노출로 계산한다.
- 자석은 기울수록 더 세게 당겨서 복원력을 깎는다. R2 적재 기준으로 1개면 허용 오차가 약 60%로, 2개면 약 20\~35%로 줄어든다.
- 폭주 결과는 DealIntro에서 라운드 시드로 미리 굴린다.

### 1.4 속 채우기 합성

| 조합 | 무게 (0초 → 3초) | 원가 | 태그 |
| --- | --- | --- | --- |
| 틀 + 납 | 1.00 kg → 1.00 kg | 100G | \[속 파내기\] |
| 틀 + 얼음 | 1.00 kg → 0.892 kg | 65G | \[속 파내기\] \[얼음/열\] |
| 틀 + 자석 | 0.60 kg + 당기는 힘 3.9 N | 120G | \[속 파내기\] \[자성\] |

합성은 정비에서만 하고 분해할 수 없다. 가방 2칸이 1칸으로 줄고 속 아이템은 천이 필요 없다. 대신 거래가 성사되면 금괴와 함께 보스에게 넘어간다. 내구도는 틀과 속 중 작은 값, 흔적은 둘의 합, 폭주는 속 아이템 기준이다.

### 1.5 거래 4회

| 거래 | 보스 정품 추 | 보스 토크 | 요구 금괴 | 지급 | 허용 무게 차 | 직후 정비 |
| --- | --- | --- | --- | --- | --- | --- |
| R1 | 1 kg 2개, 모두 B열 | 0.600 kg·m | 2개 | 220G | ±73 g | 기본 상점 |
| R2 | 1 kg 3개, 모두 B열 | 0.900 kg·m | 3개 | 330G | ±101 g | 장물아비 50% 할인 |
| R3 | 2 kg C열, 1 kg B열, 1 kg A열 | 1.260 kg·m | 4개 | 440G | ±129 g | 첩보. R4 추 배치와 백열등 여부 예고 |
| R4 | 2 kg C열, 2 kg B열, 1 kg A열 | 1.560 kg·m | 5개 | 550G | ±157 g | 액트 정산 |

허용 무게 차는 팔 0.30 m에서 잰 값이고, 양쪽 무게가 같고 전부 1층일 때 기준이다. 2층에 쌓으면 줄어든다 (R4 기준 해는 ±143 g). R4는 금괴 5개와 천을 함께 올릴 자리가 없어서 속 채우기를 써야 한다.

### 1.6 기준 해

네 거래 모두 성사되는 배치가 있음을 계산으로 확인했다. 칸은 열+행으로 적는다 (C1–C2는 C열 1\~2행).

| 거래 | 배치 | 플레이어 토크 (0초 → 3초) | 예측각 (0초 → 3초) | 도장 구간 각도 |
| --- | --- | --- | --- | --- |
| R1 | 천 A1\~B2. 금괴 C1–C2, 금괴 B3–C3 (가로). 납 A1, B1 | 0.600 → 0.600 | 0.0° → 0.0° | 0.0° |
| R2 | 천 A1\~B2. 금괴 C1–C2 1층과 2층, 금괴 B3–C3 (가로). 납 B1, B2. 얼음 A1 | 0.924 → 0.898 | −2.4° → +0.2° | −0.3° \~ 0.0° |
| R3 | 천 A1\~B2. 납 심 금괴 C1–C2, 그 위 2층에 빈 금괴. 얼음 심 금괴 A3–B3 (가로) 1층과 2층. 납 B1. 쥐 A2, 바깥 방향 | 1.296 → 1.256 | −2.9° → +0.3° | −1.0° \~ −0.1° |
| R4 | 천 없음. 얼음 심 금괴 A1–A2. 납 심 금괴 C1–C2, 그 위 2층에 얼음 심 금괴. 납 심 금괴 B3–C3 (가로) 1층과 2층 | 1.620 → 1.555 | −4.2° → +0.3° | −0.6° \~ +0.1° |

- R1에서 납 하나를 A열에서 B열로 옮기면 약 −4.6°로 실패한다.
- R2 기준 해에서 얼음이 폭주하면 1.9초에 붕괴한다. 백열등이 켜져 있으면 +3.8° \~ +5.0°로 실패한다.
- R3은 얼음 두 개가 잃는 무게를 쥐가 바깥으로 한 칸 걸어가며 일부 메운다.

얼음을 R1\~R3에 모두 쓰면 R4에 백열등이 켜진다. 그러면 R4 기준 해는 +6.3° \~ +8.5°로 실패하고, 납 심 금괴 5개 배치(원가 500G, 지급 550G)로 바꿔야 성사된다.

### 1.7 돈과 의심

- 시작 지급 (새로 정함): 현금 300G, 금괴 틀 2, 납 2, 천 1, 얼음 1. 가방 7칸, 3.25 kg.
- 현금은 칸 수 = 올림(현금 ÷ 500), 무게 = 현금 ÷ 500 kg으로 계산한다.
- 액트 정산: 빚 1,000G × 1.35 = 1,350G, 의무 상환 338G. 내면 잔여 빚 1,012G로 프로토타입 클리어, 못 내면 연체 1회 \[녹슨 축\] 카드를 보여 주고 끝낸다.
- 예상 흐름 (추정): 네 거래 전부 성사 시 지급 합계 1,540G, 기준 해대로 사면 구입비 약 730G, 정산 때 현금 약 1,100G. 한 번 실패해도 의무 상환은 가능하고 빚 전액은 못 갚는다.

| 의심 사유 | 변화 | 구분 |
| --- | --- | --- |
| 내구도 0 파손, 개당 | +40%p | 고정 |
| 저울 위 흔적 합 2\~3, 보스가 두드림 | +25%p | 고정 |
| 저울 위 흔적 합 4, 천 벗김 | 은폐가 풀려 노출 판정 | 고정 |
| 저울 위 흔적 합 5 이상 | 즉시 파기, 지급 0 | 고정 |
| 같은 태그를 2거래 연속 사용 (Lv.1) | +15%p | 고정 |
| 수평 실패, 붕괴, 즉시 파기 | +20%p | 새로 정함 |
| 노출 소품, 개당 | +20%p | 새로 정함 |
| 거래 포기 | +10%p | 새로 정함 |

### 1.8 2주 일정과 완료 기준

1. 1\~2일: 빔 강체, 힌지, 수동 토크. 디버그 슬라이더로 예측각과 실제 각 대조.
2. 3\~4일: 그리드 스냅, 2D 가방 드래그, 점유 규칙.
3. 5일: 무게중심 프리뷰.
4. 6\~7일: FSM 다섯 상태, 판정, 되감기.
5. 8일: 얼음, 쥐, 자석 곡선과 폭주, 천 은폐.
6. 9일: 정비 (상점, 수리, 합성), 내구도, 흔적, 의심.
7. 10일: 네 거래 연결, 보스 학습, 기준 해 검증. 남는 4일은 플레이테스트와 버퍼.

완료 기준은 다음 수치다.

- 같은 배치를 100회 다시 돌렸을 때 3.0초 각도 편차가 0.01° 이하.
- 얼음, 쥐, 자석이 없는 배치에서 프리뷰 예측각과 도장 구간 평균 각의 차이가 0.3° 이하.
- 1.6의 기준 해 네 개가 모두 성사.
- 되감기 왕복 중 GC 할당 0 B.
- 네 거래 한 판이 6\~8분 (20거래 25\~40분 기준으로 거래당 75\~120초).

## 2. FSM

한 거래는 다섯 상태를 한 방향으로 돌고, 되돌아가는 길은 되감기 하나뿐이다. 지급, 의심, 내구도는 Collapse&Judge의 커밋 한 곳에서만 확정한다. 커밋 전에는 어떤 수치도 바뀌지 않으므로 되감기는 부작용이 없다.

```mermaid
stateDiagram-v2
    direction LR
    state "Collapse&Judge" as CollapseJudge
    DealIntro --> Placement
    Placement --> Countdown: 종 클릭
    Countdown --> CollapseJudge: 3초 끝, 붕괴
    CollapseJudge --> Maintenance: 커밋
    Maintenance --> DealIntro: 다음 거래, R4 뒤에는 액트 정산
    Countdown --> Placement: 되감기, 라운드당 1회
    CollapseJudge --> Placement: 되감기, 라운드당 1회
    Placement --> CollapseJudge: 거래 포기, 3초 없이 판정으로
```

강조한 Countdown만 물리가 도는 구간이다. 점선은 3초를 건너뛰는 경로이고, 아래 실선은 Countdown이나 Collapse&Judge에서 Placement로 돌아가는 되감기다.

### 2.1 진입과 종료

| 상태 | 진입 조건 | 진입 시 처리 | 종료 조건과 다음 상태 |
| --- | --- | --- | --- |
| DealIntro | 런 시작, 또는 Maintenance 종료 | 거래 정의 로드, 라운드 시드 설정, 폭주 결과 미리 굴림, 보스 손이 정품 추 배치, 백열등 등 학습 결과 적용, 요구 수량과 지급액 표시. 빔은 0° 키네마틱 | 연출 2.5초 종료, 또는 0.5초 뒤 스킵 입력 → Placement |
| Placement | DealIntro 종료, 또는 되감기 완료 | 가방 UI, 그리드, 프리뷰를 켠다. 물리 스텝은 호출하지 않는다. 제한 시간 없음 (\[떨리는 손\]이면 5초) | \[거래 종\] 클릭과 검증 통과 → Countdown. \[거래 포기\] → Collapse&Judge. 제한 시간 만료 → Countdown 강제 진입 |
| Countdown | 종 클릭 | 스냅샷 저장, 보스 검사 0.8초 (흔적 합 확인), 빔을 동적으로 전환, 되감기 외 입력 잠금, 300스텝 진행과 프레임 기록 | 300스텝 완료 → Collapse&Judge. 각도 10° 도달 → 즉시 Collapse&Judge. 되감기 → Placement |
| Collapse&Judge | Countdown 종료, 포기, 즉시 파기 | 판정 계산, 결과 표시, 붕괴 연출 1.5초, 실패면 되감기 창 2.0초, 그 뒤 커밋 | 결과 패널 확인 또는 3초 뒤 자동 → Maintenance. 의심 100% → 런 종료 화면. 되감기 → Placement |
| Maintenance | 커밋 완료 | 저울 초기화, 소품을 가방으로 회수, 상점·수리·합성 UI, 거래별 사건 적용, 60초 타이머 | 타이머 0 또는 \[다음 거래\] → DealIntro. R4 뒤에는 액트 정산 화면 뒤 프로토타입 종료 |

종 클릭의 검증은 하나다. 천 밖에 보이는 금괴 수가 요구 수량 이상이어야 한다. 모자라면 종 버튼을 끄고 사유를 보여 준다.

### 2.2 예외 처리

| 상태 | 상황 | 처리 |
| --- | --- | --- |
| DealIntro | 가방의 금괴가 요구 수량보다 적다 | 경고 배너를 띄우고 진행한다. Placement에서는 \[거래 포기\]만 가능하다 |
| DealIntro | 스킵 연타 | 0.5초 전 입력은 무시하고, 스킵하면 추 배치를 완료 상태로 건너뛴다 |
| Placement | 드래그 중에 종 클릭이나 시간 만료 | 드래그를 취소하고 소품을 원래 자리로 돌린다 |
| Placement | 격자 밖, 보스 접시, 점유된 칸에 드롭 | 고스트를 빨갛게 표시하고, 놓으면 원래 자리로 돌린다 |
| Placement | 2층 금괴가 얹힌 금괴를 뺀다 | 위에 얹힌 금괴도 함께 가방으로 돌린다 |
| Placement | 천이 덮은 칸에 2층 금괴를 올린다 | 거부한다 |
| Placement | 제한 시간이 끝났는데 금괴 수량 미달 | 3초 없이 Collapse&Judge로 가서 수량 미달 실패로 처리한다 |
| Countdown | 흔적 합 5 이상 | 검사 단계에서 즉시 파기. 3초를 진행하지 않고 Collapse&Judge로 간다 |
| Countdown | 흔적 합 4 | 검사 단계에서 천을 벗긴다. 3초는 진행하고, 가려졌던 소품은 전부 노출로 판정한다 |
| Countdown | 프레임 드랍 | 벽시계가 아니라 스텝 수로 진행한다. 한 프레임에 최대 5스텝, 나머지는 다음 프레임으로 넘긴다 |
| Countdown | 일시정지, 포커스 상실 | 스텝 호출을 멈추고 복귀하면 이어서 진행한다 |
| Countdown | 각도나 각속도가 NaN | 스냅샷으로 복원하고 해석 적분기로 같은 3초를 다시 계산한다. 로그를 남긴다 |
| Countdown | 얼음 질량이 0이 된다 | 소품은 남기고 질량 0, 모델만 숨긴다 |
| Countdown | 쥐의 다음 칸이 막혔거나 접시 끝 | 이번 이동을 취소하고 다음 주기에 다시 시도한다 |
| Countdown | 쥐가 천 밖 빈칸으로 나간다 | 이동을 허용하고 판정 때 노출 1개로 계산한다 |
| Countdown | 되감기 입력이 300번째 스텝과 같은 프레임 | 입력을 먼저 처리한다. 되감기가 우선이다 |
| Collapse&Judge | 각도가 정확히 3.0° | 성사에 포함한다 (3.0° + 0.01° 이하) |
| Collapse&Judge | 성사와 파손이 함께 일어난다 | 지급한 뒤 파손 의심을 더한다. 100%에 닿으면 지급은 유지하고 런을 끝낸다 |
| Collapse&Judge | 지급으로 가방 칸이나 무게가 넘친다 | 일단 지급한다. Maintenance 60초 안에 정리하지 못하면 넘친 만큼 현금을 폐기한다 |
| Collapse&Judge | 되감기와 자동 커밋이 같은 프레임 | 되감기가 우선이다. 커밋 뒤에는 되감기를 받지 않는다 |
| Collapse&Judge | 연출 파편이 테이블 밖으로 떨어진다 | y가 −1 m 아래면 풀로 회수한다. 판정과 무관하다 |
| Maintenance | 타이머 만료 때 드래그나 모달이 열려 있다 | 드래그를 취소하고 모달을 닫은 뒤 종료 처리한다 |
| Maintenance | 구매 시 빈칸 없음, 15 kg 초과, 현금 부족 | 버튼을 끄고 사유를 보여 준다 |
| Maintenance | 합성할 수 없는 조합, 이미 속이 찬 틀 | 거부하고 사유를 보여 준다 |
| Maintenance | 내구도가 최대인 소품의 수리 | 버튼을 끈다 |
| Maintenance | 결제로 현금 자루 칸 수가 바뀐다 | 결제 직후 칸 수를 다시 계산한다 |
| 전체 | 일시정지 메뉴 | 스텝과 모든 타이머를 멈춘다. Maintenance의 60초도 멈춘다 |

### 2.3 판정 순서

위에서부터 처음 해당하는 항목이 결과다.

1. 거래 포기: 지급 0, 의심 +10%p, 내구도 소모 없음.
2. 즉시 파기 (흔적 합 5 이상): 지급 0, 의심 +20%p, 내구도 소모 없음.
3. 붕괴 (각도 10° 도달): 실패.
4. 금괴 수량 미달: 실패.
5. 도장 구간인 스텝 250\~299의 모든 표본이 ±3° 이내면 성사, 아니면 실패.

### 2.4 커밋 순서

1. 성사면 요구 수량 × 110G를 지급하고, 천 밖의 금괴를 속 아이템째 가방에서 제거한다. 실패면 금괴는 가방으로 돌아온다.
2. 3초가 진행된 거래라면 저울에 올렸던 소품의 내구도를 1씩 깎는다. 실패와 붕괴도 깎는다.
3. 내구도 0인 소품을 제거하고 개당 의심 +40%p.
4. 나머지 의심을 더한다. 두드림 +25, 노출 개당 +20, 실패 +20, Lv.1 +15.
5. 보스 기억을 갱신한다. 이번 거래의 태그를 기록하고, 액트 누적 3회가 된 태그는 다음 거래부터 카운터를 켠다.
6. 의심 100% 여부를 검사한다.

## 3. Unity 6 물리 안정화

3초 동안 움직이는 강체는 빔 하나뿐이고, 소품은 강체가 아니라 빔에 실린 질량 분포로 계산한다. 솔버가 풀 접촉이 없어서 결과가 흔들리지 않고, 프리뷰와 실제 결과가 같은 식에서 나온다.

### 3.1 구조

- 빔 Rigidbody 1개와 월드에 고정한 HingeJoint 1개를 쓴다. 접시와 소품은 빔의 자식 트랜스폼이고 Rigidbody가 없다.
- 빔의 무게중심을 피벗에 고정하고 중력 토크를 매 스텝 직접 넣는다. `useGravity`는 끈다.
- 무게중심이 피벗에서 벗어난 채 위치를 Freeze하면 PhysX는 무게중심을 축으로 돌려서 피벗이 어긋난다. 그래서 무게중심 오프셋 대신 토크로 넣는다.
- 소품을 개별 강체로 두면 3 kg 대 0.2 kg의 질량비와 접촉 지터 때문에 ±3° 판정이 실행마다 달라진다.
- 실제 강체는 붕괴 연출에만 쓴다. 판정이 끝난 뒤 소품을 풀링한 파편 강체로 바꿔 떨어뜨리고, 결과에는 영향을 주지 않는다.
- `IScaleSolver` 인터페이스 뒤에 PhysX 구현과 해석 적분기 구현을 둘 다 둔다. 해석 적분기는 3.3의 식을 그대로 적분한다. PhysX 결과가 완료 기준을 못 맞추면 구현만 바꾼다.

### 3.2 설정값

| 대상 | 항목 | 값 |
| --- | --- | --- |
| Project | Fixed Timestep | 0.01 |
| Project | `Physics.simulationMode` | `SimulationMode.Script`. Countdown과 붕괴 연출에서만 `Physics.Simulate(0.01f)`를 호출 |
| Project | Auto Sync Transforms | 끔. 동적 전환 직전에 `Physics.SyncTransforms()` 1회 |
| Project | 레이어 | Scale, ItemPick (레이캐스트 전용, 충돌 없음), Debris (Table과 Debris하고만 충돌) |
| 빔 Rigidbody | 원점 | 피벗 위치 |
| 빔 Rigidbody | `mass` | 3.0 (회전에는 쓰이지 않는다) |
| 빔 Rigidbody | `useGravity` | false |
| 빔 Rigidbody | `isKinematic` | Placement에서 true, Countdown에서 false |
| 빔 Rigidbody | `automaticCenterOfMass`, `centerOfMass` | false, (0, 0, 0) |
| 빔 Rigidbody | `automaticInertiaTensor`, `inertiaTensor` | false, (I, I, I)를 매 스텝 갱신 |
| 빔 Rigidbody | `inertiaTensorRotation` | `Quaternion.identity` |
| 빔 Rigidbody | `linearDamping`, `angularDamping` | 0, 2.0 |
| 빔 Rigidbody | `maxAngularVelocity` | 3 rad/s |
| 빔 Rigidbody | `constraints` | FreezePosition 전체, FreezeRotationX, FreezeRotationY |
| 빔 Rigidbody | `interpolation` | None. 보이는 메시는 별도 뷰 오브젝트가 이전 각도와 현재 각도를 직접 보간 |
| 빔 Rigidbody | `sleepThreshold` | 0. Countdown 진입 때 `WakeUp()` |
| 빔 Rigidbody | `solverIterations`, `solverVelocityIterations` | 12, 4 |
| HingeJoint | `connectedBody` | None (월드) |
| HingeJoint | `anchor`, `axis` | (0, 0, 0), (0, 0, 1) |
| HingeJoint | `autoConfigureConnectedAnchor` | false. `connectedAnchor`는 피벗의 월드 좌표 |
| HingeJoint | `useLimits`, `limits` | true. min −15, max +15, bounciness 0, contactDistance 0 |
| HingeJoint | `useSpring`, `useMotor` | false, false |
| HingeJoint | `enablePreprocessing`, `enableCollision` | true, false |
| HingeJoint | `breakForce`, `breakTorque` | Infinity |

Unity 6에서는 `drag`, `angularDrag`, `velocity`가 `linearDamping`, `angularDamping`, `linearVelocity`로 이름이 바뀌었다. 각도는 `hinge.angle` 대신 빔 회전에서 직접 읽어 부호 규약을 한 곳에서 관리한다. 힌지는 위치를 잡는 용도가 아니라 ±15° 리밋 용도다.

### 3.3 스텝 루프

```csharp
public sealed class ScaleSimulator : MonoBehaviour
{
    public const float Dt = 0.01f;
    public const int Steps = 300;                  // 3.00초

    [SerializeField] Rigidbody beam;
    [SerializeField] Transform pivot;
    ScaleModel model;                              // 배치된 소품에서 Sx, Sy, Iz, 추가 토크를 계산
    RewindBuffer recorder;
    float accumulator;
    int step;
    bool rustyActive;                              // [녹슨 축] 디버그 토글용

    public void Begin()                            // Countdown 진입
    {
        Physics.SyncTransforms();
        beam.isKinematic = false;
        beam.angularVelocity = Vector3.zero;
        beam.WakeUp();
        step = 0;
        accumulator = 0f;
    }

    public void Tick(float unscaledDeltaTime)      // 상태 머신이 매 프레임 호출
    {
        accumulator += unscaledDeltaTime;
        int budget = 5;                            // 프레임당 최대 5스텝
        while (accumulator >= Dt && step < Steps && budget-- > 0)
        {
            StepOnce(step * Dt);
            accumulator -= Dt;
            step++;
        }
    }

    void StepOnce(float t)
    {
        float thDeg = ThetaDeg();
        float th = thDeg * Mathf.Deg2Rad;
        Composite c = model.Evaluate(t, thDeg);    // 얼음 질량, 쥐 위치, 자석 힘을 t 시점으로 갱신

        if (Mathf.Abs(thDeg) > 3f) rustyActive = true;          // 저주가 있을 때만 사용
        else if (Mathf.Abs(thDeg) < 2.5f) rustyActive = false;
        float iz = c.Iz * (HasRustyAxis && rustyActive ? 1.5f : 1f);
        beam.inertiaTensor = new Vector3(iz, iz, iz);

        float tau = -9.81f * (c.Sx * Mathf.Cos(th) - c.Sy * Mathf.Sin(th)) + c.TauExtra;
        beam.AddTorque(pivot.forward * tau, ForceMode.Force);
        Physics.Simulate(Dt);

        recorder.Capture(step, ThetaDeg(), model);
        if (Mathf.Abs(ThetaDeg()) >= 10f) RaiseCollapse();
    }

    float ThetaDeg() => Mathf.DeltaAngle(0f, beam.rotation.eulerAngles.z);
}
```

부호는 첫날 한 번 확인한다. 플레이어 접시에만 납을 올리고 돌렸을 때 θ가 음수로 가야 한다.

### 3.4 그리드 스냅

- 접시 로컬 좌표는 원점이 접시 중심, +x가 바깥쪽(피벗 반대), +z가 보스 쪽이다. 두 접시 모두 열 번호 0이 A, 2가 C가 된다.
- 마우스 레이를 접시 면 평면(`new Plane(pan.up, pan.position)`)에 쏘고 `pan.InverseTransformPoint`로 로컬 좌표를 얻는다. Placement에서는 빔이 0°라 평면이 수평이다.
- 소품 중심은 칸 (c, r, 층)에서 로컬 ((c − 1) × 0.06, 0.02 + 0.04 × 층, (r − 1) × 0.06)에 놓는다. 금괴는 두 칸의 중간이다.
- 1층은 칸이 비어 있으면 놓을 수 있다. 2층은 금괴만, 아래 두 칸이 모두 금괴이고 천이 덮지 않았을 때만 놓을 수 있다.
- 천은 2×2의 왼쪽 아래 칸을 기준으로 4가지 위치에 스냅한다.
- 스냅 칸이 바뀌려면 커서가 칸 경계를 0.012 m(칸의 20%) 넘어야 한다. 경계에서 고스트가 떨리지 않게 하는 값이다.
- 놓을 수 없는 위치에서는 고스트를 빨갛게 하고, 놓으면 원래 자리로 돌린다.

```csharp
// size: 열 방향 칸 수, 행 방향 칸 수. 금괴 세로 (1,2), 가로 (2,1)
public static bool TrySnap(Vector3 local, Vector2Int size, Occupancy occ, out Vector3Int cell)
{
    const float C = 0.06f;
    int c = Mathf.Clamp(Mathf.RoundToInt(local.x / C - (size.x - 1) * 0.5f) + 1, 0, 3 - size.x);
    int r = Mathf.Clamp(Mathf.RoundToInt(local.z / C - (size.y - 1) * 0.5f) + 1, 0, 3 - size.y);
    for (int layer = 0; layer < 2; layer++)
    {
        if (occ.CanPlace(c, r, layer, size)) { cell = new Vector3Int(c, r, layer); return true; }
    }
    cell = default;
    return false;
}
```

### 3.5 무게중심 프리뷰 공식

합은 보스 정품 추와 플레이어 소품 전부에 대해 구한다. x는 피벗에서의 가로 거리(보스 쪽 음수, 플레이어 쪽 양수), y는 무게중심 높이(1층 −0.08, 2층 −0.04)다.

```math
S_x(t) = \sum_i m_i(t)\,x_i(t), \qquad S_y(t) = -0.10 + \sum_i m_i(t)\,y_i
```

```math
\theta^*(t) = \arctan\!\left(\frac{S_x(t) + \frac{1}{g}\sum_j x_j\,F_j(\theta^*)}{S_y(t)}\right)
```

```math
x_{com}(t) = \frac{S_x(t)}{\sum_i m_i(t)}, \qquad I_z(t) = 0.186 + \sum_i m_i(t)\,\bigl(x_i(t)^2 + y_i^2\bigr)
```

```math
|S_x| \le |S_y|\tan 3^\circ = 0.0524\,|S_y|, \qquad K_{grav} = g\,|S_y|, \qquad K_{mag} = \sum_j x_j\,F_0\cdot\frac{180}{30\pi}
```

- θ*는 정적 평형각이다. 자석이 있으면 F가 각도에 따라 달라지므로 θ* = 0에서 시작해 3회 반복 대입한다.
- 네 번째 식의 앞부분이 허용 조건이다. 양쪽 3 kg이면 S\_y가 −0.58이라 팔 0.30 m에서 약 101 g 차이까지 허용된다.
- 자석이 있으면 복원 강성이 K\_grav − K\_mag로 줄어든다. K\_mag가 K\_grav의 80% 이상이면 프리뷰에 불안정 경고를 띄운다.
- 화면에는 세 가지를 보여 준다. 빔 아래 눈금자의 무게중심 점 x\_com, 각도 게이지의 θ\*(0), θ\*(1.5), θ\*(3.0) 눈금과 ±3° 띠, θ\*(3.0) 자세의 반투명 빔.
- 배치가 바뀔 때마다 다시 계산한다. 식 평가 3회라 비용은 무시할 수 있다.
- 프리뷰는 정적 평형각만 보여 준다. 실제 빔은 0°에서 출발해 평형각을 약 27% 넘쳤다가 돌아오고, 2.5초 이후에는 평형각의 ±9% 안에 있다.
- 얼음 폭주는 실제 곡선으로 계산해 보여 준다. 자석 폭주는 정상 극성으로 계산하고 그 자석에 물음표를 붙인다.

### 3.6 3초 되감기

```csharp
public struct ItemFrame                 // 20 B
{
    public float mass;
    public Vector3 localPos;
    public byte flags;                  // 숨김, 노출, 역극성
}

public sealed class RewindBuffer        // 시작할 때 1회 할당, 약 100 KB
{
    public const int MaxItems = 16;
    readonly float[] thetaDeg = new float[ScaleSimulator.Steps];
    readonly ItemFrame[] items = new ItemFrame[ScaleSimulator.Steps * MaxItems];
    public int Count;
}

[System.Serializable]
public sealed class RoundSnapshot       // Countdown 진입 시 1회 저장, t = 0 복원용
{
    public PlacedItem[] placed;         // uid, 접시, 칸, 회전, 쥐 방향
    public uint rngState;               // xorshift32 상태
    public RampageRoll[] rolls;         // DealIntro에서 굴린 폭주 결과
    public int rewindLeft;
}
```

1. 되감기는 Countdown 중 언제든, 그리고 실패나 붕괴 판정 뒤 2.0초 안에 쓸 수 있다. 성사 뒤에는 쓸 수 없다.
2. 입력을 받으면 스텝을 멈추고, 기록을 5배속으로 거꾸로 재생한다 (최대 0.6초). 재생은 뷰 오브젝트에만 적용한다.
3. 빔을 `isKinematic = true`, 회전 0°, 각속도 0으로 돌린다.
4. `RoundSnapshot`으로 배치와 난수 상태를 복원하고 `rewindLeft`를 0으로 한다.
5. Placement로 들어간다.

복원 지점은 모든 것이 멈춰 있는 t = 0 하나뿐이다. PhysX를 거꾸로 돌리거나 중간 시점에서 다시 시뮬레이션하지 않는다. 폭주 결과는 다시 굴리지 않으므로, 되감은 뒤에는 자석이 뒤집힌다는 사실을 알고 다시 배치하게 된다.

### 3.7 첫 주에 확인할 위험

| 증상 | 원인 | 대처 |
| --- | --- | --- |
| 프리뷰 예측각과 실제 각이 0.3° 넘게 다르다 | PhysX 내부 감쇠식 차이, 관성 텐서 미갱신 | `angularDamping`을 0으로 두고 감쇠 토크 −2.0 × I × ω를 직접 넣는다 |
| 동적 전환 첫 스텝에 빔이 튄다 | 키네마틱 상태의 트랜스폼이 동기화되지 않음 | `SyncTransforms()` 뒤 각속도를 0으로 |
| 리밋에서 튕긴다 | bounciness | 0으로. 10°에서 이미 붕괴 처리하므로 리밋은 연출용이다 |
| 같은 배치인데 결과가 다르다 | 스텝 수가 프레임에 좌우됨, 난수 재굴림 | 스텝 수를 300으로 고정, 폭주는 DealIntro에서 미리 굴림 |
| 정지 중 UI 애니메이션이 멈춘다 | `Time.timeScale = 0` 사용 | timeScale은 건드리지 않고 `Simulate` 호출만 멈춘다 |
| 자석 2개 이상에서 빔이 한쪽으로 달아난다 | 자석의 음의 강성이 복원력에 근접 | 의도한 위험이다. 불안정 경고로 알린다 |

## 4. C# 데이터

정적 정의는 ScriptableObject 두 종류(`ItemDataSO`, `BossDataSO`)에 두고, 런 중에 변하는 값은 `ItemInstance`와 `BossMemory`에만 둔다. SO에는 런타임 값을 쓰지 않는다.

### 4.1 공용 열거형

```csharp
public enum ItemCategory { General, Living, Chemical }      // 최대 내구도 3, 2, 2

[System.Flags]
public enum ItemTag
{
    None = 0,
    IceHeat = 1,      // [얼음/열]
    Magnetic = 2,     // [자성]
    Living = 4,       // [생물]
    Hollow = 8,       // [속 파내기]
    Conceal = 16      // [은폐/천]
}

public enum PhysicsCurve { Constant, MassOverTime, ExtraForce, GridWalk, Cover }
public enum JudgeMode { StampWindow, WholeCountdown }
public enum CounterKind { None, HeatLamp, Stethoscope, WoodPlank, HolyFire, SealTopTwoTags }
public enum MaintenanceEvent { BasicShop, FenceHalfPrice, Intel, ActSettlement }
```

### 4.2 ItemDataSO

```csharp
[CreateAssetMenu(menuName = "RiggedScale/Item")]
public sealed class ItemDataSO : ScriptableObject
{
    [Header("식별")]
    public string id;                          // fake_gold, ice, magnet, rat, lead, cloth
    public string displayName;
    public Sprite bagIcon;
    public GameObject panPrefab;

    [Header("부피")]
    public int bagSlots = 1;
    public Vector2Int panSize = Vector2Int.one;    // 금괴 (1,2)
    public bool allowLayer2;                       // 금괴만 true
    public bool supportsLayer2;                    // 위에 금괴를 받칠 수 있는가. 금괴만 true
    public bool countsAsBar;                       // 요구 수량에 포함
    public bool exposedIfUncovered;                // 납, 얼음, 자석, 쥐 true
    public Vector2Int coverSize;                   // 천 (2,2), 나머지 (0,0)

    [Header("무게")]
    public float massKg;
    public float declaredMassKg;                   // 금괴 1.0
    public bool massCountsOnScale = true;          // 천 false

    [Header("내구도와 가격")]
    public ItemCategory category;
    public int maxDurability = 3;
    public int priceG;
    [Range(0f, 1f)] public float repairCostRate = 0.4f;

    [Header("태그")]
    public ItemTag tags;
    public ItemTag tagsWhenFilled;                 // 금괴 틀: Hollow

    [Header("물리 곡선 (0~3초)")]
    public PhysicsCurve curve;
    public AnimationCurve massMultiplier = AnimationCurve.Constant(0f, 3f, 1f);   // 얼음: (0, 1) → (3, 0.82)
    public float extraForceN;                      // 자석 3.9
    public float forceGainPerDeg = -1f / 30f;      // F = F0 × (1 + gain × θ°)
    public Vector2 forceGainClamp = new Vector2(0.5f, 1.5f);
    public float walkIntervalSec;                  // 쥐 1.0
    public float walkLerpSec = 0.25f;

    [Header("폭주 (내구도 1)")]
    public bool hasRampage;
    public AnimationCurve rampageMassMultiplier;   // 얼음: (0, 1) → (2, 0)
    [Range(0f, 1f)] public float rampageFlipChance;    // 자석 0.3
    public float rampageWalkIntervalSec;           // 쥐 0.5

    [Header("합성")]
    public bool isShell;                           // 금괴 틀
    public bool canBeCore;                         // 납, 얼음, 자석
}
```

### 4.3 ItemInstance

```csharp
[System.Serializable]
public sealed class ItemInstance
{
    public int uid;
    public ItemDataSO data;                 // 세이브할 때는 data.id 문자열로 저장
    public int durability;
    public int trace;
    public ItemInstance core;               // 합성: 틀 안의 속 아이템. 없으면 null

    public ItemInstance(int uid, ItemDataSO data)
    {
        this.uid = uid;
        this.data = data;
        durability = data.maxDurability;
    }

    // 내구도, 흔적, 태그는 틀과 속을 합쳐서 본다
    public bool IsFilled => core != null;
    public int Durability => IsFilled ? Mathf.Min(durability, core.durability) : durability;
    public int TraceTotal => trace + (core != null ? core.trace : 0);
    public ItemTag Tags => IsFilled ? data.tags | data.tagsWhenFilled | core.data.tags : data.tags;
    public bool IsBroken => Durability <= 0;

    // 곡선과 폭주는 속 아이템이 있으면 속 아이템 기준
    public ItemInstance Active => core ?? this;
    public bool IsRampage => Active.data.hasRampage && Active.durability == 1;

    public float MassAt(float t, float meltRateMul)        // 백열등이면 meltRateMul = 3
        => OwnMassAt(t, meltRateMul) + (core != null ? core.OwnMassAt(t, meltRateMul) : 0f);

    float OwnMassAt(float t, float meltRateMul)
    {
        if (!data.massCountsOnScale) return 0f;
        if (data.curve != PhysicsCurve.MassOverTime) return data.massKg;
        bool rampage = data.hasRampage && durability == 1;
        AnimationCurve curve = rampage ? data.rampageMassMultiplier : data.massMultiplier;
        float lost = (1f - curve.Evaluate(t)) * meltRateMul;
        return data.massKg * Mathf.Clamp01(1f - lost);
    }

    public float ExtraForceN(float thetaDeg, bool flipped)  // flipped: DealIntro에서 굴린 역극성
    {
        ItemDataSO d = Active.data;
        if (d.curve != PhysicsCurve.ExtraForce) return 0f;
        float gain = Mathf.Clamp(1f + d.forceGainPerDeg * thetaDeg, d.forceGainClamp.x, d.forceGainClamp.y);
        return (flipped ? -1f : 1f) * d.extraForceN * gain;
    }

    // 합성
    public bool TryInsertCore(ItemInstance c)
    {
        if (!data.isShell || core != null || c == null || !c.data.canBeCore || c.core != null) return false;
        core = c;
        return true;
    }

    // 수리: 원가의 40% (올림), 내구도 최대 복구, 흔적 +1
    public int BaseCostG => data.priceG + (core != null ? core.data.priceG : 0);
    public int RepairCostG => Mathf.CeilToInt(BaseCostG * data.repairCostRate);
    public bool CanRepair => durability < data.maxDurability || (core != null && core.durability < core.data.maxDurability);

    public void Repair()
    {
        durability = data.maxDurability;
        if (core != null) core.durability = core.data.maxDurability;
        trace++;
    }

    // 커밋에서만 호출
    public void CommitUse()
    {
        durability--;
        if (core != null) core.durability--;
    }
}

[System.Serializable]
public struct PlacedItem                    // 배치 정보는 인스턴스와 분리한다
{
    public int uid;
    public bool onBossPan;
    public Vector3Int cell;                 // x: 열 0~2 (A~C), y: 행 0~2, z: 층 0~1
    public bool rotated;                    // 금괴 가로 배치
    public sbyte walkDir;                   // 쥐: +1 바깥, -1 안쪽
}
```

### 4.4 BossDataSO

```csharp
[System.Serializable]
public struct BossWeight
{
    public float massKg;
    public Vector2Int cell;                 // x: 열 0~2 (A~C), y: 행 0~2
}

[System.Serializable]
public struct RoundDef
{
    public int requiredBars;
    public int payoutPerBarG;               // 110
    public BossWeight[] weights;
    public float placementTimeLimitSec;     // 0이면 무제한
    public MaintenanceEvent eventAfter;
}

[System.Serializable]
public struct CounterDef
{
    public CounterKind kind;                // 고리대금업자: HeatLamp
    public ItemTag triggerTag;              // IceHeat
    public float meltRateMul;               // 3.0
}

[CreateAssetMenu(menuName = "RiggedScale/Boss")]
public sealed class BossDataSO : ScriptableObject
{
    [Header("식별과 연출")]
    public string id;                       // moneylender
    public string displayName;
    public Sprite silhouette;
    public GameObject handsPrefab;

    [Header("판정")]
    public float toleranceDeg = 3f;
    public float collapseDeg = 10f;
    public JudgeMode judgeMode = JudgeMode.StampWindow;
    public int stampWindowStartStep = 250;  // 2.5초

    [Header("학습")]
    public int lv1ConsecutiveRounds = 2;
    public int lv1SuspicionAdd = 15;
    public int lv2UsesInAct = 3;
    public CounterDef counter;

    [Header("의심 (%p)")]
    public int breakAdd = 40;
    public int traceKnockAdd = 25;
    public int traceKnockAt = 2;
    public int traceUncoverAt = 4;
    public int traceVoidAt = 5;
    public int failAdd = 20;
    public int exposedAddPerItem = 20;
    public int forfeitAdd = 10;

    [Header("거래")]
    public RoundDef[] rounds;               // 액트1: 4개
}

[System.Serializable]
public sealed class BossMemory              // 런타임 전용
{
    public int[] usesInAct = new int[5];    // 태그 비트 순서대로 액트 내 사용 횟수
    public ItemTag lastRoundTags;           // Lv.1의 2연속 판정용
    public bool counterActive;              // Lv.2 카운터가 켜졌는가
}
```

복리 35%, 의무 상환 25%, 현금 500G당 1칸·1 kg, 가방 9칸·15 kg 같은 런 규칙은 `RunRulesSO` 하나에 모은다. 필드는 2단계에서 저주와 액트 구조를 정할 때 함께 확정한다.

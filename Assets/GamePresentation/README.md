# GamePresentation

화면 표시 · 연출 담당 (프로그래머 B 영역). 코어(`GameMainSystem`)는 여기를 모른다 —
의존은 **한 방향으로만** 흐른다: Presentation → Core.

```
Assets/GamePresentation/
├── Art/Chain/chain_placeholder.png   세로로 이어지는 사슬 (플레이스홀더)
├── Materials/                        에디터 메뉴가 Chain.mat 을 여기 만든다
└── Scripts/
    ├── ChainScroller.cs              사슬 길이 · 흐름
    ├── PaintingHanger.cs             사슬에 매달려 내려오는 그림
    └── Editor/ChainSetup.cs          텍스처 임포트 설정 + 머티리얼 생성
```

## 사슬 세팅 (5분)

1. 메뉴 **`ArtInspector > 사슬 머티리얼 셋업`** — 텍스처 임포트 설정을 잡고 `Chain.mat`을 만든다.
2. `GameObject > 3D Object > Quad` 생성 → 방금 만든 `Chain.mat`을 씌운다.
3. Quad에 **`ChainScroller`** 추가. `anchorY`는 사슬이 매달릴 천장 높이,
   `tileWorldHeight`는 링크 2개가 차지할 세로 길이 — 이 값으로 링크 크기를 맞춘다.
4. 그림용 `SpriteRenderer` 오브젝트를 하나 만들고, 빈 오브젝트에 **`PaintingHanger`**를 붙여
   `chain` / `painting` / `paintingRenderer` 세 칸을 채운다.

`ChainScroller`를 단독으로 써서 배경에 사슬을 늘어뜨려도 된다. `idleScrollSpeed`만 0이 아니면
컨베이어처럼 계속 흐른다.

## 코어에 붙이기

`PaintingHanger`는 `InspectionSession`을 직접 모른다. 세션을 들고 있는 쪽에서 이렇게 물린다:

```csharp
// 그림이 올라오면 사슬로 내리고, 판정이 끝나면 걷어 올린 뒤 다음 장을 부른다
session.PaintingPresented += p => hanger.Present(SpriteFor(p));
session.Judged           += _ => hanger.Retract();

// 이동 중에는 입력을 막는다 — 안 그러면 내려오는 도중에 판정이 들어간다
if (!hanger.IsMoving && Input.GetKeyDown(KeyCode.F)) session.Judge(Verdict.Fake);
```

`SpriteFor(p)`는 `p.BaseArtwork.artwork`를 돌려주면 된다. Tell 오버레이를 겹치는 건 별개 작업이다
(`code-skeleton.md`의 "그림 렌더링 규격" 참고).

## 알아둘 것

- **Quad를 써야 한다. SpriteRenderer는 안 된다.** `Sprites/Default` 셰이더가 `_MainTex_ST`를
  무시해서 타일링·오프셋이 통째로 먹지 않는다. 사슬이 안 흐르면 십중팔구 이것 때문이다.
- **URP로 갈 거면** `Unlit/Transparent`가 분홍색으로 뜬다. `ChainSetup.cs`의 셰이더 이름을
  `Universal Render Pipeline/Unlit`으로 바꿀 것.
- **정렬**: Unlit/Transparent와 스프라이트는 같은 렌더 큐(3000)라 앞뒤가 섞일 수 있다.
  사슬과 그림의 z를 명시적으로 벌려 두는 게 안전하다.
- **텍스처는 플레이스홀더다.** 절차적으로 그린 것이라 회색 박스 대용이다.
  아트 리소스가 오면 같은 규격(세로로 이음매 없이 반복, 한 주기에 링크 2개)으로 갈아끼우면
  코드는 그대로 돌아간다.

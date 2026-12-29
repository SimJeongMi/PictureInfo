# 기억앨범 아이폰 빌드 매뉴얼

맥에서 이 저장소를 받아 아이폰에 앱을 설치하는 방법입니다. 위에서부터 순서대로 따라 하면 됩니다.

저장소 주소: https://github.com/SimJeongMi/PictureInfo

## 준비물

- 맥 (저장 공간 40GB 이상 비워 두기를 권장)
- 아이폰 (iOS 15 이상)과 연결 케이블
- Apple 계정 (무료 계정도 가능)
- Unity 계정 (무료)

## 1. 프로그램 설치

**Xcode**

1. App Store에서 **Xcode**를 설치합니다.
2. 한 번 실행해서 약관에 동의하고, iOS 구성 요소를 설치하라고 나오면 설치합니다.

**Unity**

1. https://unity.com/download 에서 **Unity Hub**를 설치하고 로그인합니다. 라이선스를 물으면 본인에게 맞는 것을 고릅니다 (개인은 보통 Personal).
2. Safari 주소창에 아래 주소를 넣으면 Unity Hub에 설치 화면이 뜹니다.

   ```
   unityhub://6000.4.4f1/360f97ecca93
   ```

   뜨지 않으면 https://unity.com/releases/editor/archive 에서 **6000.4.4f1**을 찾아 설치합니다.
3. 모듈을 고르는 화면에서 **iOS Build Support**를 꼭 체크합니다.

> 버전은 반드시 **6000.4.4f1**이어야 합니다. 이미 설치했는데 iOS 모듈이 빠졌다면 Unity Hub → Installs → 6000.4.4f1의 톱니바퀴 → Add modules에서 추가합니다.

## 2. 코드 받기

터미널을 열고 한 줄씩 입력합니다. 개발자 도구를 설치하라는 창이 뜨면 설치한 뒤 다시 입력합니다.

```bash
cd ~/Documents
```

```bash
git clone https://github.com/SimJeongMi/PictureInfo.git
```

문서 폴더 안에 `PictureInfo` 폴더가 생깁니다.

## 3. Unity에서 Xcode 프로젝트 만들기

1. Unity Hub → Projects → **Add** → **Add project from disk**에서 `PictureInfo` 폴더를 고릅니다.
2. 목록에서 프로젝트를 눌러 엽니다. 처음 열 때는 오래 걸릴 수 있습니다.
3. 위쪽 메뉴에서 **File → Build Profiles**를 엽니다.
4. 왼쪽에서 **iOS**를 고르고 **Switch Platform**을 누릅니다.
5. 끝나면 **Build**를 누르고, 프로젝트 폴더 안에 `Builds/iOS` 폴더를 새로 만들어 고릅니다.
6. 빌드가 끝나면 그 폴더 안에 `Unity-iPhone.xcodeproj`가 생깁니다.

## 4. Xcode에서 서명 설정하기

1. `Unity-iPhone.xcodeproj`를 더블클릭해서 엽니다.
2. **Xcode → Settings → Accounts**에서 본인 Apple 계정을 추가합니다.
3. 왼쪽 목록 맨 위의 **Unity-iPhone**을 누르고, TARGETS에서 **Unity-iPhone**을 고릅니다.
4. **Signing & Capabilities** 탭에서
   - **Automatically manage signing**을 체크합니다.
   - **Team**에서 본인 계정을 고릅니다.
   - **Bundle Identifier**를 본인만의 값으로 바꿉니다. 예: `com.본인영문이름.pictureinfo`

## 5. 아이폰에 설치하기

1. 아이폰을 케이블로 연결하고, 아이폰에서 **이 컴퓨터를 신뢰**를 누릅니다.
2. 아이폰의 **설정 → 개인정보 보호 및 보안 → 개발자 모드**를 켜고 재시동합니다 (iOS 16 이상). 메뉴가 안 보이면 Xcode를 켠 채로 다시 연결해 봅니다.
3. Xcode 위쪽 가운데에서 연결한 아이폰을 고릅니다.
4. 왼쪽 위 **실행(▶)** 을 누릅니다. 첫 빌드는 오래 걸릴 수 있습니다.
5. 아이폰에 "신뢰하지 않는 개발자"라고 나오면 **설정 → 일반 → VPN 및 기기 관리**에서 본인 계정을 신뢰한 뒤 다시 실행합니다.

> 무료 Apple 계정으로 설치한 앱은 **7일이 지나면 열리지 않습니다.** 그때는 아이폰을 연결하고 다시 ▶를 누르면 됩니다.

## 6. 설치한 뒤 확인하기

아이폰에서는 아직 시험해 보지 않은 앱입니다. **중요한 사진 대신 테스트용 사진**으로 확인해 주세요.

- [ ] 앱이 열리고 화면이 잘리지 않는다
- [ ] 사진을 불러올 수 있다
- [ ] 사진에서 얼굴을 찾는다
- [ ] 얼굴에 이름과 전화번호를 넣고 저장할 수 있다
- [ ] **백업 → 백업 켜기**에서 폴더를 고를 수 있다. '나의 iPhone'에 고를 폴더가 없으면 새 폴더를 만든다
- [ ] 백업 화면에 마지막 백업 시각이 나온다
- [ ] 앱을 지우고 Xcode에서 다시 설치한 뒤, **백업 → 백업한 앨범 불러오기**로 아까 고른 폴더를 고르면 사진과 이름이 돌아온다

주소록에서 고르기는 안드로이드에만 있는 기능이라 아이폰에서는 버튼이 나오지 않는 것이 정상입니다.

## 코드가 바뀌었을 때

```bash
cd ~/Documents/PictureInfo
```

```bash
git pull
```

그다음 3번의 Build부터 다시 합니다. 같은 폴더를 고르면 어떻게 할지 묻는데, **Append**를 고르면 Xcode에서 해 둔 서명 설정이 유지됩니다. **Replace**를 고르면 4번을 다시 해야 합니다.

## 문제가 생기면

| 증상 | 해결 방법 |
|---|---|
| Build Profiles에서 iOS를 쓸 수 없다 | Unity Hub에서 iOS Build Support를 추가하고 Unity를 다시 켭니다. |
| `Signing for "Unity-iPhone" requires a development team` | 4번에서 Team을 고릅니다. |
| `Failed to register bundle identifier` | 이미 쓰이는 값입니다. Bundle Identifier를 다른 값으로 바꿉니다. |
| 아이폰이 Xcode 목록에 없다 | 잠금을 풀고 다시 연결한 뒤, 신뢰와 개발자 모드를 확인합니다. |
| 아이폰의 iOS 버전을 지원하지 않는다고 나온다 | Xcode를 최신 버전으로 업데이트합니다. |
| `BackupFolder.mm`에서 오류가 난다 | 직접 고치지 말고 아래 내용을 보내 주세요. |

해결되지 않으면 **빨간색 오류 메시지 전체**와 **Xcode, iOS 버전**을 캡처해서 저장소 주소를 준 사람에게 보내 주세요. 계정 이메일은 가리고 보내도 됩니다.

# Baseball Dynasty v0.50 — Alpha 검증 및 빌드 가이드

## 개발 범위

가상의 10구단, 2027년부터 시즌을 진행하는 구단주 경영 시뮬레이션입니다.
v0.50은 소스 기준 알파 마일스톤이며, 실행 파일 배포 완료나 모든 테스트의 통과를 의미하지 않습니다.

## Unity에서 시작하기

1. 저장소의 main 브랜치를 최신 상태로 받습니다.
2. Unity Hub에서 프로젝트 루트 폴더를 추가합니다. 권장 에디터: Unity 6000.3.5f2.
3. 패키지 복원 및 스크립트 컴파일이 완료될 때까지 기다립니다.
4. Assets/Scenes/Main.unity를 열고 Play를 누릅니다. 기본 UI는 런타임에 생성됩니다.
5. Android 플레이어를 만들려면 Unity Hub에서 Android Build Support, SDK/NDK Tools, OpenJDK를 설치합니다. Windows 플레이어는 Windows Build Support 모듈을 설치합니다.

## 자동 검증

- [ ] Unity Console에 컴파일 오류가 없다.
- [ ] Baseball Dynasty > Release > Check Alpha Settings 성공.
- [ ] Baseball Dynasty > Tests > Integration Suite 성공 (30개).
- [ ] Baseball Dynasty > Release > Run Release Gate 성공 (30개 + 3시즌 장기 테스트).
- [ ] 필요 시 Long Run - 10 Seasons 및 All Difficulties (5 Seasons Each) 수행. 밸런스 경고를 별도로 검토.

자동 테스트는 실제 사용자의 저장 슬롯에 접근하지 않습니다. 결과는 Unity Console 및 Temp/BaseballDynastyDiagnostics/에서 확인합니다.

배치 모드 예시(프로젝트 경로에서 실행):

```
Unity -batchmode -quit -projectPath . -executeMethod BaseballDynastyAlphaBuild.RunReleaseGate -logFile -
```

## 수동 플레이 체크리스트

- [ ] 가로 16:9, 가로 19.5:9 및 노치/펀치홀 기기에서 텍스트, 버튼, 스크롤, 모달 터치 확인.
- [ ] 한글 구단명·구단주명·연고지를 입력하고 색상 선택/난이도 변경 후 창단.
- [ ] 신규 구단의 창단 자금·뉴스·모기업 목표 확인.
- [ ] 프런트 인사, 예산, 스카우팅, 사업 계약, 시설 투자 및 선수 영입 시 현금·기록 반영 확인.
- [ ] 4월까지 일정 진행 후 1·2군 경기/순위/부상·재무 화면 확인.
- [ ] 9월 신인 드래프트 도중 저장·불러오기 및 지명 종료 후 진행 확인.
- [ ] 포스트시즌, 시상식, 12월 연봉·FA 협상 및 다음 해 1월 진입 확인.
- [ ] 수동 저장 3개, 이어하기, 저장 후 타이틀, 백업 복원의 안내 및 상태 확인.
- [ ] 앱 종료 후 재실행해 구단을 이어서 운영. 중요한 경영 결정은 수동 저장 또는 일정 진행으로 확정.
- [ ] 실제 Android 기기 설치 및 플레이, Windows 실행 파일 실행, 장기 진행 시 저장 소요 시간 및 메모리 검토.

## 빌드

Unity에서 Build Profiles로 목표 플랫폼을 활성화하고 스크립트 재임포트를 기다립니다.
이후 Baseball Dynasty > Release에서 다음 메뉴를 선택합니다.

- Build Windows Alpha → Builds/Alpha-0.50.0/windows-[UTC timestamp]/BaseballDynasty.exe
- Build Android Alpha APK → Builds/Alpha-0.50.0/android-[UTC timestamp]/BaseballDynasty.apk

빌드 메뉴는 설정을 점검하지만 자동 검증 및 실제 기기 테스트를 대신하지 않습니다. 파일명은 빌드 시점별로 분리되고 Builds/는 Git 추적에서 제외됩니다.
Android APK는 알파 설치용이며 스토어 배포용 서명·AAB 및 정식 패키지 식별자 설정은 별도 준비가 필요합니다. 기존 저장 경로를 보호하기 위해 회사명·제품명·현재 애플리케이션 식별자 설정은 변경하지 않았습니다.

## 알려진 사항

- 모바일 가로 UI를 대상으로 하며 실제 기기에서의 안전 영역·한글 입력·성능 검증은 별도로 필요합니다.
- 경기 감독 AI, 재정 및 선수 성장 밸런스는 알파 단계입니다. 실제 10시즌 결과의 검토 및 조정은 Unity 실행 이후 진행합니다.
- 기존 저장 형식 21 유지. 이전 파일은 백업을 보관하고 복원할 때 전체 무결성을 검사합니다. 오래된 대형 저장 파일을 교체하는 시간은 늘어날 수 있습니다.
- 포함된 폰트는 Noto Sans CJK KR Regular의 OFL 1.1 서브셋(별도 이름 및 라이선스)입니다. 전체 한글 완성형을 포함하며 전체 CJK 한자나 모든 Unicode 기호를 보장하지 않습니다. 라이선스는 타이틀과 Assets/Resources/BaseballDynastyUI-LICENSE.txt, 빌드 출력의 FONT-LICENSE.txt에서 확인할 수 있습니다.
- 현재 소스 변경과 GitHub 반영은 확인 가능하지만 Unity 에디터/SDK가 없는 환경에서는 컴파일, 자동 테스트 실행, 실행 파일 생성 및 기기 테스트를 완료한 것으로 처리하지 않습니다.

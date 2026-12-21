# Baseball Dynasty 자동 빌더 (Windows)
 
게임 소스와 별도로 실행하는 Windows 10/11용 포터블 도구입니다. 설치 프로그램이나 Python이 필요하지 않으며, Windows PowerShell 5.1 / .NET WinForms를 사용합니다.
 
## 준비
 
- Git for Windows (GitHub 저장소 접근 권한 필요, 비공개라면 Git Credential Manager로 인증)
- Unity Hub 및 선택한 커밋의 Unity Editor (현재 프로젝트 6000.3.5f2), 정상 활성화된 라이선스
- Android 빌드 시 Android Build Support, SDK/NDK Tools, OpenJDK. Windows 빌드 시 Windows Build Support (사용 중인 스크립팅 백엔드에 따라 모듈 필요)
- 여러 GB 이상의 여유 디스크 공간 (첫 클론 및 Unity 라이브러리 생성).
 
## 사용
 
1. 이 폴더의 세 실행 관련 파일(Start-AutoBuilder.cmd, AutoBuilder.ps1, BatchBuild.cs.txt)을 같은 폴더에 유지합니다.
2. Start-AutoBuilder.cmd를 더블클릭합니다. Windows PowerShell 실행 제한은 해당 프로세스에만 적용되며 시스템 정책은 변경하지 않습니다. 출처를 확인한 파일만 실행하세요.
3. 브랜치/태그/커밋을 입력합니다. 기본 main은 GitHub 최신 main. 이전 커밋은 7~40자리 SHA(원격 브랜치/태그에서 내려받은 이력에 포함되어 있어야 함)로 선택할 수 있습니다.
4. APK, AAB, Windows 중 하나를 고릅니다. Unity.exe 경로를 비우면 해당 커밋의 ProjectVersion.txt에 명시된 버전을 기본 Unity Hub 경로에서 찾습니다. 사용자 지정 설치 경로는 찾기 버튼으로 지정합니다.
5. 결과 저장 폴더를 선택한 뒤 업데이트 + 빌드를 누릅니다. 처음에는 클론/임포트 때문에 오래 걸릴 수 있습니다. Release Gate는 선택 사항이며, 선택하면 해당 커밋의 기존 통합 테스트 및 3시즌 장기 검증이 빌드 전에 실행됩니다. 지원하지 않는 옛 커밋은 해당 옵션을 해제해야 합니다.
6. 상태와 Unity 로그를 확인합니다. 성공한 뒤 Windows 실행 또는 결과 폴더를 엽니다. Windows 배포 시 Player 폴더 전체가 필요합니다.
 
## Android 서명
 
APK는 직접 설치용, AAB는 앱 번들입니다. 기존 사용자 키스토어를 선택하고 키스토어 비밀번호, 별칭, 키 비밀번호를 입력하면 해당 키로 빌드합니다. 키스토어를 입력하지 않으면 테스트용 빌드이며 Play Console 제출용으로 사용하지 않습니다. 비밀번호는 앱 자체 설정/작업 요청/명령줄에 쓰지 않고 Unity 프로세스에만 환경 변수로 전달합니다. Unity 및 빌드 도구의 로그에 민감 정보가 포함될 가능성이 있으므로 외부 공유 전 로그를 점검하세요. 기존 앱의 업로드 키, 패키지명, 증가하는 버전 코드, 대상 API, 정책 준수 여부 등 스토어 요건은 별도로 확인해야 합니다. 이 도구는 Play Console에 업로드하지 않습니다.
 
## 안전한 빌드 폴더
 
- 소스 캐시는 %LOCALAPPDATA%\BaseballDynastyAutoBuilder\checkout입니다. 사용 중인 Unity 원본 프로젝트, 기존 Git 작업 트리, 저장 게임은 건드리지 않습니다. 캐시 안에 개인 작업을 저장하지 마세요. 빌드할 때마다 원격을 fetch하고 선택한 커밋으로 강제 체크아웃합니다. 소유권 파일과 원격 주소가 일치할 때만 이 작업을 합니다.
- 앱 자체의 설정(커밋 선택, 출력 폴더, Unity 경로, 대상, 테스트 선택)만 로컬에 저장합니다. Android 비밀번호는 재실행할 때 다시 입력해야 합니다.
- 같은 앱의 빌드가 중복 실행되지 않도록 잠금을 사용합니다. 빌드 중지 시 작업 프로세스와 하위 프로세스를 종료하며, 불완전한 출력이 남을 수 있습니다.
- Unity 빌드 드라이버는 캐시의 Assets/Editor에 임시로 복사합니다. 정상 종료 및 예외 처리 시 제거합니다. 중지 후 드라이버가 남더라도 동일 경로에 다시 복사합니다. 커밋 자체에 드라이버가 존재하면 충돌 방지를 위해 중단합니다.
- 원격 저장소의 Unity 에디터 스크립트를 실행하므로 본인의 신뢰하는 커밋만 빌드하세요.
 
## 결과
 
각 실행은 시간, 대상, 고유 ID별 폴더를 만듭니다. Player/에 APK/AAB/EXE와 필요한 파일이 생성됩니다. commit.txt, build-steps.log, unity.log, result.json으로 소스 및 실행 결과를 확인할 수 있습니다. 성공은 Unity 프로세스 종료 코드 0, BuildReport.Success, 성공 표시, 실제 파일의 존재와 크기를 모두 확인한 상태입니다. 점검 단계 진행률은 실제 Unity 빌드의 소요 시간 비율이 아닙니다.
 
## 현재 제약
 
Windows GUI 및 Unity 빌드 실기 검증은 Windows와 라이선스가 준비된 Unity 환경에서 필요합니다. 자동 업로드, 상시 백그라운드 감시, 외부 CI 서비스 연결은 포함되지 않습니다.

# JIT PULSE 1.0.0

**JIT STUDIO**  
BUILT WITH AI. INSPIRED BY HUMANITY.

Windows 11 x64용 로컬 하드웨어 모니터입니다. ZIP을 전부 풀고 같은 폴더 안의 **JitPulse.exe**를 실행하세요. .NET 런타임이 포함돼 있습니다. 실행 파일만 다른 위치로 옮기면 동작하지 않습니다. 별도 서비스나 드라이버를 설치하지 않습니다.

## 사용 방법

- 대시보드에서 각 카드를 눌러 상세 화면으로 이동합니다. 여러 장치가 있으면 대시보드에는 종류별 첫 장치를 표시하며 저장장치는 NVMe를 우선합니다. 왼쪽 메뉴와 성능 기록에서 다른 장치도 확인할 수 있습니다.
- 그래프는 각 장치의 대표 사용률 또는 디스크 활성 시간을 0~100% 범위로 그립니다. 오른쪽 끝이 최신 값이며 시작 직후에는 관측한 시간만 그립니다. 표의 최소·최대·산술평균은 실행 또는 초기화 이후 유효한 표본 전체를 기준으로 합니다.
- **성능 기록 → CSV 내보내기**는 현재 통계 한 세트를 저장합니다. **기록 시작**을 누르면 중지하거나 종료할 때까지 한 파일에 표본이 추가됩니다. 하단 경로 위에 포인터를 올리면 전체 경로가 보입니다. 통계 초기화는 기존 파일을 삭제하지 않습니다.
- CSV는 BOM이 있는 UTF-8입니다. 시간은 UTC 오프셋이 있는 ISO 8601입니다. 기기와 지표별 한 행이며 Count는 통계에 포함된 표본 수입니다. 로그 파일은 자동 순환하지 않으므로 장시간 기록 시 여유 공간을 확인하세요.
- **설정**에서 한국어·영어, 다크·라이트, 센서 주기 0.5/1/2/5초, 기록 주기 1/2/5/10/30/60/300초, 저장 폴더를 선택합니다. 기본 갱신은 1초, 기본 로그 간격은 5초입니다. 센서 응답과 갱신 속도에 따라 기록 시점이 늦어질 수 있습니다.
- **트레이로 숨기기**로 백그라운드 수집을 유지합니다. 아이콘에 포인터를 올려 CPU와 GPU 정보를 보고 더블클릭해 복원합니다. 창 닫기 또는 트레이 메뉴의 종료로 수집을 끝냅니다.
- Windows 시작 시 자동 실행은 기본적으로 꺼져 있습니다. 활성화하면 현재 사용자 HKCU의 Software\Microsoft\Windows\CurrentVersion\Run 아래 JIT PULSE 값에 실행 경로를 등록합니다. 이동하거나 제거하기 전에 설정에서 끄세요.

## 데이터와 센서 한계

설정은 %LOCALAPPDATA%\JIT STUDIO\JIT PULSE\settings.json에 저장됩니다. 기본 CSV 위치는 Windows 문서 폴더 아래 JIT PULSE입니다. 앱에서 광고, 로그인, 텔레메트리, 클라우드 업로드를 사용하지 않습니다. 동기화되는 문서 폴더를 사용한다면 로컬 전용 폴더를 선택할 수 있습니다. CSV에는 장치 모델과 시간별 측정값이 포함됩니다.

지원되지 않는 값, 접근할 수 없는 센서, CPU 온도나 전력의 무효 0은 N/A로 표시됩니다. GPU 팬 정지와 유휴 사용률의 0은 유효합니다. 센서 접근을 위해 보안 기능을 끄지 마세요. 권한 상승을 자동 요청하지 않으며 전압, 팬, 클럭 설정을 변경하지 않습니다.

CPU 코어별 값은 Windows CPU 토폴로지와 논리 프로세서 센서가 대응하면 같은 물리 코어의 스레드 평균입니다. 대응하지 않으면 라이브러리의 코어 이름을 사용합니다. 클럭 (OS)는 Windows 보고값이며 실제 부스트 클럭과 다를 수 있습니다. 설치 RAM과 운영체제가 사용할 수 있는 RAM의 차이는 하드웨어 예약 등으로 발생합니다. 저장장치 용량과 전송률은 10진 GB 및 MB/s입니다.

SMART는 약 60초마다 NVMe의 Critical Warning 또는 Windows의 장애 예측 플래그를 확인합니다. OK는 해당 경고가 없다는 의미이며 전체 디스크 검사를 대신하지 않습니다. NVMe의 WARN 뒤에는 원본 경고 비트가 표시됩니다. 디스크 교체 뒤에는 앱을 재시작해 장치 정보를 갱신하세요.

## 빌드 및 자체 검사

Windows 11 x64와 .NET 10 SDK를 사용합니다. 최초 복원에는 NuGet 접근 또는 같은 패키지가 있는 캐시가 필요합니다. 프로젝트 폴더에서 PowerShell로 실행합니다.

```powershell
dotnet restore --locked-mode -p:SelfContained=true
dotnet publish -c Release -r win-x64 --self-contained true --no-restore -p:DebugType=None -o ..\publish
Start-Process ..\publish\JitPulse.exe -ArgumentList '--test' -Wait -PassThru
```

긴 검사는 --test-long을 사용합니다. 검사 중 실제 센서를 읽고 창을 전환하며 %TEMP%\JitPulse-고유번호 아래 test.txt, CSV, 화면 캡처, 테스트용 설정을 생성합니다. 앱의 실제 설정 파일과 자동 실행 등록은 변경하지 않습니다. test.txt의 마지막 DONE을 확인하세요.

## 구성

- Sensors.cs와 Nvme.cs는 LibreHardwareMonitorLib, Windows API, WMI를 이용한 읽기 전용 수집기입니다.
- Monitor.cs의 Dashboard, Card, Metric은 변경 알림과 통계, 그래프 데이터를 관리하는 뷰 모델입니다. Options는 설정을 저장합니다.
- MainWindow.xaml과 코드 비하인드는 화면 바인딩, 탐색, Windows 트레이, 주기적 수집과 파일 작업을 연결합니다. TraceView.cs는 WPF 그래프를 그립니다.
- Checks.cs는 실제 앱에서 구동되는 자체 검사입니다.

JIT STUDIO 원본 코드는 [MIT 라이선스](LICENSE)를 따릅니다. 외부 구성 요소의 라이선스와 소스 위치는 [의존성 고지](THIRD_PARTY_NOTICES.md)에서 확인할 수 있습니다. 배포본은 무서명 포터블 빌드입니다.

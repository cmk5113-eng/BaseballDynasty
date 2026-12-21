param([switch]$Worker,[string]$JobPath)
$ErrorActionPreference='Stop'
$root=Join-Path $env:LOCALAPPDATA 'BaseballDynastyAutoBuilder'
$repo='https://github.com/cmk5113-eng/BaseballDynasty.git'
$script:appScript=$PSCommandPath
$tool=Split-Path -Parent $script:appScript
$utf8=New-Object System.Text.UTF8Encoding($false)
function Quote-Arg([string]$s){if($s.Contains('"')){throw 'Invalid quote in argument.'};return '"'+($s -replace '(\\+)$','$1$1')+'"'}
function Args-Line([string[]]$a){return (($a|ForEach-Object{Quote-Arg $_}) -join ' ')}
function Find-Git {
    $g=Get-Command git.exe -ErrorAction SilentlyContinue
    if($g){return $g.Source}
    $p=Join-Path $env:ProgramFiles 'Git\cmd\git.exe'
    if(Test-Path -LiteralPath $p -PathType Leaf){return $p}
    throw 'Git for Windows를 설치하세요. https://git-scm.com/download/win'
}
function Find-Unity([string]$version){
    $p=Join-Path $env:ProgramFiles ("Unity\Hub\Editor\"+$version+"\Editor\Unity.exe")
    if(Test-Path -LiteralPath $p -PathType Leaf){return $p};return ''
}
function Write-Json($path,$obj){[IO.File]::WriteAllText($path,($obj|ConvertTo-Json -Depth 5),$utf8)}
function Run-Worker {
    $cfg=Get-Content -LiteralPath $JobPath -Raw -Encoding UTF8|ConvertFrom-Json
    $job=Split-Path -Parent $JobPath
    $ops=Join-Path $job 'build-steps.log'
    $unityLog=Join-Path $job 'unity.log'
    $status=Join-Path $job 'status.txt'
    $result=Join-Path $job 'result.json'
    $marker=Join-Path $job 'unity-build.ok'
    $sessionLock=$null;$injected=$null;$staging=$null;$commit='';$output='';$code=1
    $secretNames=@('BD_KEYSTORE','BD_STORE_PASS','BD_KEY_ALIAS','BD_KEY_PASS')
    $signing=@{}
    foreach($name in $secretNames){$signing[$name]=[Environment]::GetEnvironmentVariable($name,'Process');[Environment]::SetEnvironmentVariable($name,$null,'Process')}
    $cache=Join-Path $root 'checkout'
    $owner=Join-Path $root 'checkout-owned.txt'
    function Stage([int]$n,[string]$msg){
        [IO.File]::WriteAllText($status,"$n|$msg",$utf8)
        [IO.File]::AppendAllText($ops,"[$n%] $msg"+[Environment]::NewLine,$utf8)
    }
    function Run-Process([string]$exe,[string[]]$a,[string]$dir,[switch]$AllowFail){
        $id=[Guid]::NewGuid().ToString('N')
        $stdout=Join-Path $job "$id.stdout.tmp";$stderr=Join-Path $job "$id.stderr.tmp"
        try{
            $p=Start-Process -FilePath $exe -ArgumentList (Args-Line $a) -WorkingDirectory $dir -WindowStyle Hidden -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru
            $null=$p.Handle;$p.WaitForExit();$exit=$p.ExitCode
            $outText=if(Test-Path -LiteralPath $stdout){[IO.File]::ReadAllText($stdout)}else{''}
            $errText=if(Test-Path -LiteralPath $stderr){[IO.File]::ReadAllText($stderr)}else{''}
            if($outText){[IO.File]::AppendAllText($ops,$outText+[Environment]::NewLine,$utf8)}
            if($errText){[IO.File]::AppendAllText($ops,$errText+[Environment]::NewLine,$utf8)}
            if($exit -ne 0 -and !$AllowFail){throw "$(Split-Path -Leaf $exe) 종료 코드 $exit. 로그를 확인하세요."}
            return [pscustomobject]@{Code=$exit;Output=([string]$outText).Trim()}
        }finally{Remove-Item -LiteralPath $stdout,$stderr -Force -ErrorAction SilentlyContinue}
    }
    function Git([string[]]$a,[string]$dir=$cache,[switch]$AllowFail){return Run-Process $git $a $dir -AllowFail:$AllowFail}
    try{
        New-Item -ItemType Directory -Path $root -Force|Out-Null
        Stage 5 '빌드 도구 확인'
        $sessionLock=[IO.File]::Open((Join-Path $root 'build.lock'),'OpenOrCreate','ReadWrite','None')
        $git=Find-Git
        $env:GIT_TERMINAL_PROMPT='0'
        if($cfg.Ref -notmatch '^[A-Za-z0-9][A-Za-z0-9._/-]{0,149}$' -or $cfg.Ref.Contains('..') -or $cfg.Ref.Contains('//')){throw '브랜치/태그/커밋 형식 오류'}
        if($cfg.Kind -notin @('Windows','APK','AAB')){throw '지원하지 않는 빌드 대상'}
        Stage 12 '격리된 Git 작업 폴더 준비'
        if(!(Test-Path -LiteralPath $cache)){
            $staging=Join-Path $root ('clone-'+[Guid]::NewGuid().ToString('N'))
            Git @('clone','--no-checkout','--origin','origin',$repo,$staging) $root|Out-Null
            Move-Item -LiteralPath $staging -Destination $cache
            $staging=$null
            [IO.File]::WriteAllText($owner,$repo,$utf8)
        }
        if(!(Test-Path -LiteralPath (Join-Path $cache '.git') -PathType Container) -or !(Test-Path -LiteralPath $owner -PathType Leaf) -or [IO.File]::ReadAllText($owner) -ne $repo){throw '캐시 소유권 확인 실패. 기존 폴더를 변경하지 않았습니다.'}
        if((Git @('remote','get-url','origin')).Output -ne $repo){throw '캐시 원격 저장소가 변경되었습니다.'}
        Stage 22 'GitHub 업데이트 및 커밋 확인'
        Git @('fetch','--prune','--tags','origin')|Out-Null
        $candidates=@("refs/remotes/origin/$($cfg.Ref)","refs/tags/$($cfg.Ref)")
        if($cfg.Ref -match '^[a-fA-F0-9]{7,40}$'){$candidates+=$cfg.Ref}
        foreach($candidate in $candidates){
            $r=Git @('rev-parse','--verify',($candidate+'^{commit}')) -AllowFail
            if($r.Code -eq 0 -and $r.Output -match '^[a-f0-9]{40}$'){$commit=$r.Output;break}
        }
        if(!$commit){throw '브랜치/태그/커밋을 찾을 수 없습니다.'}
        Git @('checkout','--detach','--force',$commit)|Out-Null
        if((Git @('rev-parse','HEAD')).Output -ne $commit){throw '체크아웃 커밋 검증 실패'}
        [IO.File]::WriteAllText((Join-Path $job 'commit.txt'),$commit,$utf8)
        Stage 35 "커밋 $($commit.Substring(0,7)) 선택 완료"
        $versionText=Get-Content -LiteralPath (Join-Path $cache 'ProjectSettings\ProjectVersion.txt') -Raw
        $versionMatch=[regex]::Match($versionText,'(?m)^m_EditorVersion:\s*(\S+)\s*$')
        if(!$versionMatch.Success){throw 'Unity 프로젝트 버전 확인 실패'}
        $version=$versionMatch.Groups[1].Value
        $unity=$cfg.Unity;if([String]::IsNullOrWhiteSpace($unity)){$unity=Find-Unity $version}
        if(!$unity -or !(Test-Path -LiteralPath $unity -PathType Leaf) -or (Split-Path -Leaf $unity) -ine 'Unity.exe'){throw "Unity $version 를 설치하거나 Unity.exe 경로를 지정하세요."}
        $editorVersion=Split-Path -Leaf (Split-Path -Parent (Split-Path -Parent $unity))
        if($editorVersion -match '^\d+\.\d+\.\d+[abfp]\d+$' -and $editorVersion -ne $version){throw "Unity $version 필요 (선택: $editorVersion)"}
        Stage 42 "Unity $version / $($cfg.Kind) 빌드 준비"
        $relativeDriver='Assets/Editor/BDLocalAutoBuildEntry.cs'
        if((Git @('ls-files','--',$relativeDriver,($relativeDriver+'.meta'))).Output){throw '빌드 임시 파일과 저장소 파일 충돌'}
        $injected=Join-Path $cache $relativeDriver
        New-Item -ItemType Directory -Path (Split-Path -Parent $injected) -Force|Out-Null
        Copy-Item -LiteralPath (Join-Path $tool 'BatchBuild.cs.txt') -Destination $injected -Force
        $ext=switch($cfg.Kind){'Windows'{'exe'} 'APK'{'apk'} 'AAB'{'aab'}}
        $artifactDir=Join-Path $job 'Player'
        New-Item -ItemType Directory -Path $artifactDir -Force|Out-Null
        $output=Join-Path $artifactDir "BaseballDynasty.$ext"
        $env:BD_EXPECTED_UNITY=$version;$env:BD_BUILD_KIND=$cfg.Kind
        $env:BD_BUILD_OUTPUT=$output;$env:BD_BUILD_OK=$marker
        $env:BD_RELEASE_GATE=if($cfg.ReleaseGate){'1'}else{'0'}
        $platform=if($cfg.Kind -eq 'Windows'){'Win64'}else{'Android'}
        Stage 50 'Unity 컴파일 및 빌드 중 (로그 확인)'
        foreach($name in $secretNames){[Environment]::SetEnvironmentVariable($name,$signing[$name],'Process')}
        Run-Process $unity @('-batchmode','-nographics','-quit','-projectPath',$cache,'-buildTarget',$platform,'-executeMethod','BDLocalAutoBuildEntry.Run','-logFile',$unityLog) $cache|Out-Null
        if(!(Test-Path -LiteralPath $marker -PathType Leaf) -or !(Test-Path -LiteralPath $output -PathType Leaf) -or (Get-Item -LiteralPath $output).Length -le 0){throw '성공 표시 또는 결과 파일 누락'}
        if($cfg.Kind -eq 'Windows' -and !(Test-Path -LiteralPath (Join-Path $artifactDir 'BaseballDynasty_Data') -PathType Container)){throw 'Windows Data 폴더 누락'}
        Stage 100 '빌드 완료'
        Write-Json $result @{Success=$true;Commit=$commit;Artifact=$output;Kind=$cfg.Kind;Message='빌드 성공';SignedWithCustomKey=[bool]$env:BD_KEYSTORE}
        $code=0
    }catch{
        $msg=$_.Exception.Message
        [IO.File]::AppendAllText($ops,"ERROR: $msg"+[Environment]::NewLine,$utf8)
        [IO.File]::WriteAllText($status,"0|실패: $msg",$utf8)
        Write-Json $result @{Success=$false;Commit=$commit;Artifact='';Kind=$cfg.Kind;Message=$msg}
    }finally{
        if($injected){Remove-Item -LiteralPath $injected,($injected+'.meta') -Force -ErrorAction SilentlyContinue}
        if($staging -and (Test-Path -LiteralPath $staging)){Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue}
        foreach($name in $secretNames){[Environment]::SetEnvironmentVariable($name,$null,'Process')}
        $signing.Clear()
        if($sessionLock){$sessionLock.Dispose()}
    }
    exit $code
}
if($Worker){Run-Worker;exit 1}

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()
New-Item -ItemType Directory -Path $root -Force|Out-Null
$settings=Join-Path $root 'settings.json'
$saved=$null
if(Test-Path -LiteralPath $settings){try{$saved=Get-Content -LiteralPath $settings -Raw -Encoding UTF8|ConvertFrom-Json}catch{}}
$script:running=$null;$script:job='';$script:cancelled=$false;$script:artifact='';$script:logView=''
$bg=[Drawing.Color]::FromArgb(22,28,39);$panel=[Drawing.Color]::FromArgb(35,44,60)
$fg=[Drawing.Color]::FromArgb(232,240,249);$muted=[Drawing.Color]::FromArgb(168,188,212);$accent=[Drawing.Color]::FromArgb(53,139,217)
$form=New-Object Windows.Forms.Form
$form.Text='Baseball Dynasty - 자동 빌더';$form.StartPosition='CenterScreen';$form.ClientSize=New-Object Drawing.Size(980,780)
$form.MinimumSize=New-Object Drawing.Size(1000,820);$form.BackColor=$bg;$form.ForeColor=$fg
$form.Font=New-Object Drawing.Font('Malgun Gothic',9);$form.AutoScaleMode='Dpi';$form.AutoScroll=$true
function Label([string]$txt,[int]$x,[int]$y,[int]$w=180,[int]$h=25){
    $c=New-Object Windows.Forms.Label;$c.Text=$txt;$c.SetBounds($x,$y,$w,$h);$c.ForeColor=$muted;$form.Controls.Add($c);return $c
}
function TextBox([string]$txt,[int]$x,[int]$y,[int]$w,[bool]$password=$false){
    $c=New-Object Windows.Forms.TextBox;$c.Text=$txt;$c.SetBounds($x,$y,$w,25);$c.BackColor=$panel;$c.ForeColor=$fg
    $c.BorderStyle='FixedSingle';$c.UseSystemPasswordChar=$password;$form.Controls.Add($c);return $c
}
function Button([string]$txt,[int]$x,[int]$y,[int]$w,[int]$h=30,[bool]$primary=$false){
    $c=New-Object Windows.Forms.Button;$c.Text=$txt;$c.SetBounds($x,$y,$w,$h);$c.FlatStyle='Flat'
    $c.BackColor=if($primary){$accent}else{$panel};$c.ForeColor=$fg;$c.FlatAppearance.BorderColor=[Drawing.Color]::FromArgb(70,87,109)
    $form.Controls.Add($c);return $c
}
function Choose-File($box,[string]$filter){
    $dlg=New-Object Windows.Forms.OpenFileDialog;$dlg.Filter=$filter;$dlg.CheckFileExists=$true
    if($dlg.ShowDialog($form) -eq 'OK'){$box.Text=$dlg.FileName};$dlg.Dispose()
}
function Choose-Folder($box){
    $dlg=New-Object Windows.Forms.FolderBrowserDialog
    if(Test-Path -LiteralPath $box.Text -PathType Container){$dlg.SelectedPath=$box.Text}
    if($dlg.ShowDialog($form) -eq 'OK'){$box.Text=$dlg.SelectedPath};$dlg.Dispose()
}
function Notify-User([string]$msg){[Windows.Forms.MessageBox]::Show($form,$msg,'자동 빌더','OK','Information')|Out-Null}
$heading=Label 'Baseball Dynasty | Auto Builder' 24 15 900 42
$heading.Font=New-Object Drawing.Font('Malgun Gothic',19,[Drawing.FontStyle]::Bold);$heading.ForeColor=$fg
Label 'cmk5113-eng/BaseballDynasty · 독립 빌드 작업 폴더 · Windows 전용' 26 60 915 26|Out-Null
Label '브랜치 / 태그 / 커밋' 26 100 184|Out-Null
$refBox=TextBox 'main' 210 97 728
Label '빌드 형식' 26 137 184|Out-Null
$kindBox=New-Object Windows.Forms.ComboBox;$kindBox.SetBounds(210,134,220,26);$kindBox.DropDownStyle='DropDownList'
$kindBox.Items.AddRange(@('APK','AAB','Windows'));$kindBox.SelectedIndex=0;$kindBox.BackColor=$panel;$kindBox.ForeColor=$fg;$form.Controls.Add($kindBox)
$gate=New-Object Windows.Forms.CheckBox;$gate.Text='빌드 전 Release Gate (3시즌 포함)'
$gate.SetBounds(460,134,478,29);$gate.ForeColor=$fg;$form.Controls.Add($gate)
Label 'Unity.exe (비우면 자동 탐색)' 26 175 184|Out-Null
$unityBox=TextBox '' 210 172 600;$pickUnity=Button '찾기' 820 170 118
$pickUnity.Add_Click({Choose-File $unityBox 'Unity Editor (Unity.exe)|Unity.exe'})
Label '빌드 결과 저장 폴더' 26 213 184|Out-Null
$defaultOutput=Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'BaseballDynastyBuilds'
$outputBox=TextBox $defaultOutput 210 210 600;$pickOut=Button '찾기' 820 208 118
$pickOut.Add_Click({Choose-Folder $outputBox})
Label 'Android 서명 (선택)' 26 253 184|Out-Null
$storeBox=TextBox '' 210 250 600;$pickStore=Button '키스토어' 820 248 118
$pickStore.Add_Click({Choose-File $storeBox 'Android keystore (*.keystore;*.jks)|*.keystore;*.jks|All files (*.*)|*.*'})
Label '키스토어 비밀번호' 26 288 184|Out-Null
$storePass=TextBox '' 210 285 265 $true
Label '키 별칭' 495 288 90|Out-Null
$aliasBox=TextBox '' 590 285 348
Label '키 비밀번호' 26 325 184|Out-Null
$keyPass=TextBox '' 210 322 265 $true
Label '미설정 시 테스트용 Android 빌드 (스토어 제출용 아님)' 495 320 450 35|Out-Null
$start=Button '업데이트 + 빌드' 26 369 250 42 $true
$stop=Button '중지' 290 369 115 42
$folder=Button '결과 폴더' 420 369 160 42
$runPlayer=Button 'Windows 실행' 594 369 160 42
$openLog=Button 'Unity 로그 열기' 766 369 172 42
$stop.Enabled=$false;$folder.Enabled=$false;$runPlayer.Enabled=$false;$openLog.Enabled=$false
$progress=New-Object Windows.Forms.ProgressBar;$progress.SetBounds(26,429,912,12);$progress.Style='Continuous';$progress.Maximum=100;$form.Controls.Add($progress)
$state=Label '대기 중 · GitHub에서 지정 커밋을 내려받습니다.' 26 452 912 38
$state.ForeColor=$fg;$state.Font=New-Object Drawing.Font('Malgun Gothic',10,[Drawing.FontStyle]::Bold)
$log=New-Object Windows.Forms.TextBox;$log.SetBounds(26,498,912,248);$log.Multiline=$true;$log.ReadOnly=$true
$log.ScrollBars='Both';$log.WordWrap=$false;$log.BackColor=[Drawing.Color]::FromArgb(13,19,28);$log.ForeColor=$fg
$log.Font=New-Object Drawing.Font('Consolas',9);$form.Controls.Add($log)
Label 'Git/Unity 설치 필요 · 비밀번호는 저장하지 않음 · 진행률은 작업 단계 기준' 26 751 910 24|Out-Null
if($saved){
    if($saved.Ref){$refBox.Text=$saved.Ref}
    if($saved.Kind -in @('APK','AAB','Windows')){$kindBox.SelectedItem=$saved.Kind}
    if($saved.Unity){$unityBox.Text=$saved.Unity}
    if($saved.Output){$outputBox.Text=$saved.Output}
    $gate.Checked=[bool]$saved.ReleaseGate
}
$inputs=@($refBox,$kindBox,$unityBox,$outputBox,$storeBox,$storePass,$aliasBox,$keyPass,$pickUnity,$pickOut,$pickStore,$gate)
function Set-Busy([bool]$busy){foreach($c in $inputs){$c.Enabled=!$busy};$start.Enabled=!$busy;$stop.Enabled=$busy}
$start.Add_Click({
    if($script:running){return}
    try{
        $ref=$refBox.Text.Trim();$kind=[string]$kindBox.SelectedItem
        if(!$ref){throw '브랜치 또는 커밋을 입력하세요.'}
        if(!$outputBox.Text.Trim()){throw '결과 저장 폴더를 입력하세요.'}
        $outRoot=[IO.Path]::GetFullPath($outputBox.Text.Trim())
        $cachePath=[IO.Path]::GetFullPath((Join-Path $root 'checkout'))
        if($outRoot.TrimEnd('\') -ieq $cachePath -or $outRoot.StartsWith($cachePath+'\',[StringComparison]::OrdinalIgnoreCase)){throw '빌드 캐시 내부에는 결과를 저장할 수 없습니다.'}
        if($unityBox.Text.Trim() -and !(Test-Path -LiteralPath $unityBox.Text.Trim() -PathType Leaf)){throw 'Unity.exe를 찾을 수 없습니다.'}
        $sign=$kind -ne 'Windows' -and ![String]::IsNullOrWhiteSpace($storeBox.Text)
        if($sign -and (!(Test-Path -LiteralPath $storeBox.Text -PathType Leaf) -or !$aliasBox.Text.Trim() -or !$storePass.Text -or !$keyPass.Text)){throw '키스토어, 별칭, 두 비밀번호를 모두 입력하세요.'}
        if($kind -eq 'AAB' -and !$sign){
            if([Windows.Forms.MessageBox]::Show($form,'사용자 키스토어가 없습니다. 테스트용 AAB로 빌드할까요? (Play 스토어 제출용 아님)','서명 안내','YesNo','Warning') -ne 'Yes'){return}
        }
        Find-Git|Out-Null
        $jobName=(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+$kind+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8)
        $script:job=Join-Path $outRoot $jobName;New-Item -ItemType Directory -Path $script:job -Force|Out-Null
        $config=@{Ref=$ref;Kind=$kind;Unity=$unityBox.Text.Trim();Output=$outRoot;ReleaseGate=$gate.Checked}
        Write-Json $settings $config;$request=Join-Path $script:job 'request.json';Write-Json $request $config
        $psi=New-Object Diagnostics.ProcessStartInfo;$psi.FileName=Join-Path $PSHOME 'powershell.exe'
        $psi.Arguments=Args-Line @('-NoProfile','-ExecutionPolicy','Bypass','-File',$script:appScript,'-Worker','-JobPath',$request)
        $psi.UseShellExecute=$false;$psi.CreateNoWindow=$true
        foreach($name in @('BD_KEYSTORE','BD_STORE_PASS','BD_KEY_ALIAS','BD_KEY_PASS')){$psi.EnvironmentVariables.Remove($name)}
        if($sign){
            $psi.EnvironmentVariables['BD_KEYSTORE']=[IO.Path]::GetFullPath($storeBox.Text)
            $psi.EnvironmentVariables['BD_STORE_PASS']=$storePass.Text
            $psi.EnvironmentVariables['BD_KEY_ALIAS']=$aliasBox.Text.Trim()
            $psi.EnvironmentVariables['BD_KEY_PASS']=$keyPass.Text
        }
        $script:cancelled=$false;$script:artifact='';$script:logView=''
        $folder.Enabled=$true;$openLog.Enabled=$false;$runPlayer.Enabled=$false
        $progress.Value=0;$state.Text='작업 시작 중';$log.Clear()
        $script:running=[Diagnostics.Process]::Start($psi);foreach($name in @('BD_KEYSTORE','BD_STORE_PASS','BD_KEY_ALIAS','BD_KEY_PASS')){$psi.EnvironmentVariables.Remove($name)}
        $storePass.Clear();$keyPass.Clear();Set-Busy $true
    }catch{Notify-User $_.Exception.Message;$script:running=$null;Set-Busy $false}
})
function Stop-Build {
    if(!$script:running -or $script:running.HasExited){return}
    if([Windows.Forms.MessageBox]::Show($form,'현재 빌드를 중단할까요? 미완성 결과는 사용하지 마세요.','중지','YesNo','Warning') -ne 'Yes'){return}
    try{
        $killer=Start-Process -FilePath (Join-Path $env:SystemRoot 'System32\taskkill.exe') -ArgumentList "/PID $($script:running.Id) /T /F" -WindowStyle Hidden -PassThru
        $killer.WaitForExit()
        if($killer.ExitCode -ne 0 -and !$script:running.HasExited){throw '프로세스를 종료하지 못했습니다.'}
        $script:cancelled=$true;$state.Text='중지 요청됨'
    }catch{Notify-User $_.Exception.Message}
}
$stop.Add_Click({Stop-Build})
$folder.Add_Click({if($script:job -and (Test-Path -LiteralPath $script:job)){Invoke-Item -LiteralPath $script:job}})
$openLog.Add_Click({$p=Join-Path $script:job 'unity.log';if(Test-Path -LiteralPath $p){Invoke-Item -LiteralPath $p}})
$runPlayer.Add_Click({if($script:artifact -and (Test-Path -LiteralPath $script:artifact)){Start-Process -FilePath $script:artifact -WorkingDirectory (Split-Path -Parent $script:artifact)}})
$timer=New-Object Windows.Forms.Timer;$timer.Interval=900
$timer.Add_Tick({
    if(!$script:job){return}
    try{
        $statusPath=Join-Path $script:job 'status.txt';$unityPath=Join-Path $script:job 'unity.log'
        $stepPath=Join-Path $script:job 'build-steps.log';$resultPath=Join-Path $script:job 'result.json'
        $openLog.Enabled=Test-Path -LiteralPath $unityPath
        if($script:running -and (Test-Path -LiteralPath $statusPath)){
            $s=(Get-Content -LiteralPath $statusPath -Raw -Encoding UTF8) -split '\|',2
            if($s.Count -eq 2){$progress.Value=[Math]::Max(0,[Math]::Min(100,[int]$s[0]));$state.Text=$s[1]}
        }
        $parts=@()
        if(Test-Path -LiteralPath $stepPath){$parts+=@(Get-Content -LiteralPath $stepPath -Tail 35 -Encoding UTF8)}
        if(Test-Path -LiteralPath $unityPath){$parts+='---- Unity ----';$parts+=@(Get-Content -LiteralPath $unityPath -Tail 180 -Encoding UTF8)}
        $view=$parts -join [Environment]::NewLine
        if($view -ne $script:logView){$script:logView=$view;$log.Text=$view;$log.SelectionStart=$log.TextLength;$log.ScrollToCaret()}
        if($script:running -and $script:running.HasExited){
            $ok=$false;$r=$null
            if(!$script:cancelled -and $script:running.ExitCode -eq 0 -and (Test-Path -LiteralPath $resultPath)){
                $r=Get-Content -LiteralPath $resultPath -Raw -Encoding UTF8|ConvertFrom-Json
                $ok=$r.Success -and (Test-Path -LiteralPath $r.Artifact -PathType Leaf)
            }
            if($ok){$script:artifact=$r.Artifact;$progress.Value=100;$state.Text="빌드 성공 | $($r.Commit.Substring(0,7)) | $($r.Kind)";$runPlayer.Enabled=$r.Kind -eq 'Windows'}
            elseif($script:cancelled){$progress.Value=0;$state.Text='빌드 중지됨 · 미완성 결과'}
            else{$progress.Value=0;if($state.Text -notlike '실패:*'){$state.Text='빌드 실패 · 로그를 확인하세요.'}}
            $script:running.Dispose();$script:running=$null;Set-Busy $false
        }
    }catch{# Log may be locked briefly; retry next tick.
    }
})
$timer.Start()
$form.Add_FormClosing({param($sender,$e);if($script:running -and !$script:running.HasExited){Stop-Build;if(!$script:running.HasExited){$e.Cancel=$true}}})
[void]$form.ShowDialog()
$timer.Stop();$timer.Dispose();$form.Dispose()

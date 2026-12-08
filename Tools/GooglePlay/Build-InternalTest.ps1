param(
    [string]$UnityPath = 'C:\Program Files\Unity\Hub\Editor\6000.0.58f2\Editor\Unity.exe',
    [string]$OutputDirectory,
    [int]$VersionCode = 1,
    [string]$CacheProject,
    [switch]$Resume,
    [switch]$CreateUploadKey
)

$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
if (!$OutputDirectory) { $OutputDirectory = Join-Path $projectRoot "Builds/GooglePlay/$stamp" }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if ($VersionCode -lt 1) { throw 'VersionCode must be positive and unused in Play Console.' }
$familyConfig = Get-Content -Raw -LiteralPath (Join-Path $projectRoot 'Assets/LearningApp/Resources/LearningApp/FamilyConnection.json') | ConvertFrom-Json
$onlineConfig = Get-Content -Raw -LiteralPath (Join-Path $projectRoot 'Assets/LearningApp/Resources/LearningApp/OnlineConfig.json') | ConvertFrom-Json
if ($onlineConfig.baseUrl -notmatch '^https://' -or ($familyConfig.serviceUrl -and $familyConfig.serviceUrl -ne $onlineConfig.baseUrl)) {
    throw 'Set a production HTTPS origin for quiz rooms. If enabled, the guardian service must use the same origin. Tools/Deprem App/Family/Service Configuration.'
}
$externalKeystore = ![string]::IsNullOrWhiteSpace($env:DEPREM_ANDROID_KEYSTORE_PATH)
$keyDirectory = Join-Path $env:LOCALAPPDATA 'Deprem/GooglePlaySigning'
$passwordFile = Join-Path $keyDirectory 'upload-password.dpapi'
$keystore = if ($externalKeystore) { $env:DEPREM_ANDROID_KEYSTORE_PATH } else { Join-Path $keyDirectory 'deprem-upload.p12' }
$hasKey = Test-Path -LiteralPath $keystore -PathType Leaf
if ($CreateUploadKey -and ($externalKeystore -or $hasKey -or (Test-Path -LiteralPath $passwordFile))) {
    throw 'CreateUploadKey requires a new local signing location. Existing signing material is never overwritten.'
}
if (!$hasKey -and !$CreateUploadKey) {
    throw 'Supply the registered upload key if already enrolled in Play. For a first enrollment or an approved key reset, choose -CreateUploadKey to create a new key.'
}
if ($externalKeystore) {
    if (!$env:DEPREM_ANDROID_KEYSTORE_PASSWORD -or !$env:DEPREM_ANDROID_KEY_ALIAS -or !$env:DEPREM_ANDROID_KEY_PASSWORD) {
        throw 'Provide the upload keystore password, key alias and key password in the signing environment.'
    }
} elseif (!$CreateUploadKey -and !(Test-Path -LiteralPath $passwordFile -PathType Leaf)) {
    throw 'Restore the matching DPAPI password file or use DEPREM_ANDROID_KEYSTORE_PATH and its signing environment variables.'
}
if (!(Test-Path -LiteralPath $UnityPath)) { throw 'Matching Unity Editor is missing.' }
$androidTools = Join-Path (Split-Path $UnityPath) 'Data/PlaybackEngines/AndroidPlayer'
$keytool = Join-Path $androidTools 'OpenJDK/bin/keytool.exe'
if (!(Test-Path -LiteralPath $keytool)) { throw 'Install matching Android Build Support first.' }
$workRoot = Join-Path $projectRoot ".codex_tmp/google_play_20261013/$stamp"
$buildProject = Join-Path $workRoot 'project'
if ($Resume) {
    $previous = Get-Content -LiteralPath (Join-Path $OutputDirectory 'build-state.json') -Raw | ConvertFrom-Json
    $buildProject = [IO.Path]::GetFullPath($previous.snapshot)
    $allowed = [IO.Path]::GetFullPath((Join-Path $projectRoot '.codex_tmp/google_play_20261013')) + [IO.Path]::DirectorySeparatorChar
    if ($previous.source -ne $projectRoot -or $previous.versionCode -ne $VersionCode -or !$buildProject.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Resume does not match this project, version, and private snapshot directory.'
    }
    if (!(Test-Path -LiteralPath (Join-Path $buildProject 'Assets/Editor/GooglePlayBuildSession.cs'))) { throw 'Prepared build snapshot is missing.' }
    foreach ($configName in @('FamilyConnection.json','OnlineConfig.json')) {
        $relative = Join-Path 'Assets/LearningApp/Resources/LearningApp' $configName
        if ((Get-FileHash -LiteralPath (Join-Path $buildProject $relative)).Hash -ne (Get-FileHash -LiteralPath (Join-Path $projectRoot $relative)).Hash) {
            throw 'The snapshot has different online service settings. Start a new store build.'
        }
    }
    $workRoot = Split-Path $buildProject
} elseif (Test-Path -LiteralPath $buildProject) { throw 'Refusing to overwrite a build snapshot.' }
New-Item -ItemType Directory -Path $buildProject,$OutputDirectory -Force | Out-Null

function Copy-Tree([string]$From, [string]$To, [string]$Log, [string[]]$Extra = @()) {
    & robocopy.exe $From $To /E /XJ /R:1 /W:1 /COPY:DAT /DCOPY:DAT /NFL /NDL /NP "/LOG:$Log" @Extra | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Snapshot copy failed: $From (see $Log)." }
}

$state = [ordered]@{ source = $projectRoot; snapshot = $buildProject; output = $OutputDirectory; versionCode = $VersionCode; stage = 'copying' }
$state | ConvertTo-Json | Set-Content (Join-Path $OutputDirectory 'build-state.json')
if (!$Resume) {
    foreach ($folder in @('Assets','Packages','ProjectSettings')) {
        Copy-Tree (Join-Path $projectRoot $folder) (Join-Path $buildProject $folder) (Join-Path $workRoot "copy-$folder.log")
    }
    if ($CacheProject) {
        $cache = Join-Path ([IO.Path]::GetFullPath($CacheProject)) 'Library'
        if (!(Test-Path -LiteralPath $cache)) { throw 'Cache project Library is missing.' }
        Copy-Tree $cache (Join-Path $buildProject 'Library') (Join-Path $workRoot 'copy-cache.log') @('/XD','Bee','UnitySkills','TempArtifacts','Search','BuildProfiles','StateCache','/XF','*-lock','*.pid','UndoData.bin','UndoStack.bin')
    } else {
        $cache = Join-Path $projectRoot 'Library/PackageCache'
        if (Test-Path -LiteralPath $cache) {
            Copy-Tree $cache (Join-Path $buildProject 'Library/PackageCache') (Join-Path $workRoot 'copy-packages.log')
        }
    }
}

if (!$externalKeystore) {
    if ($CreateUploadKey) {
        if (!(Test-Path -LiteralPath $keyDirectory)) {
            New-Item -ItemType Directory -Path $keyDirectory | Out-Null
            $acl = Get-Acl -LiteralPath $keyDirectory
            $acl.SetAccessRuleProtection($true, $false)
            $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User
            $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($sid,'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
            Set-Acl -LiteralPath $keyDirectory -AclObject $acl
        }
        $bytes = [byte[]]::new(48)
        $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
        try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
        $secret = ConvertTo-SecureString ([Convert]::ToBase64String($bytes)) -AsPlainText -Force
    } else {
        $secret = (Get-Content -LiteralPath $passwordFile -Raw).Trim() | ConvertTo-SecureString
    }
    $env:DEPREM_ANDROID_KEYSTORE_PASSWORD = [Net.NetworkCredential]::new('', $secret).Password
    $env:DEPREM_ANDROID_KEY_PASSWORD = $env:DEPREM_ANDROID_KEYSTORE_PASSWORD
    $env:DEPREM_ANDROID_KEYSTORE_PATH = $keystore
    $env:DEPREM_ANDROID_KEY_ALIAS = 'deprem-upload'
}
$env:DEPREM_ANDROID_BUILD_PATH = Join-Path $OutputDirectory "Deprem-Internal-$VersionCode.aab"
$env:DEPREM_ANDROID_WINDOWS_TRUST = '1'
$env:DEPREM_PLAY_VERSION_CODE = "$VersionCode"
$env:DEPREM_ANDROID_SDK_PATH = Join-Path $androidTools 'SDK'
$env:DEPREM_ANDROID_NDK_PATH = Join-Path $androidTools 'NDK'
$env:DEPREM_ANDROID_JDK_PATH = Join-Path $androidTools 'OpenJDK'
$env:DEPREM_ANDROID_GRADLE_PATH = Join-Path $androidTools 'Tools/gradle'
try {
    if ($CreateUploadKey) {
        $secret | ConvertFrom-SecureString | Out-File -LiteralPath $passwordFile -NoClobber
        & $keytool -genkeypair -keystore $keystore -storetype PKCS12 -alias $env:DEPREM_ANDROID_KEY_ALIAS -keyalg RSA -keysize 4096 -validity 10000 -dname 'CN=Deprem Upload, O=LootBAG Studios' -storepass:env DEPREM_ANDROID_KEYSTORE_PASSWORD -keypass:env DEPREM_ANDROID_KEY_PASSWORD
        if ($LASTEXITCODE -ne 0) {
            if (!(Test-Path -LiteralPath $keystore)) { Remove-Item -LiteralPath $passwordFile }
            throw 'Upload-key generation failed.'
        }
    }
    & $keytool -exportcert -rfc -keystore $keystore -alias $env:DEPREM_ANDROID_KEY_ALIAS -storepass:env DEPREM_ANDROID_KEYSTORE_PASSWORD -file (Join-Path $OutputDirectory 'upload-certificate.pem')
    if ($LASTEXITCODE -ne 0) { throw 'Upload-certificate export failed.' }

    # This helper is created only in the disposable Editor folder; no player code is added.
    $helper = @'
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Deprem.Learning.Editor;
public static class GooglePlayBuildSession
{
    public static void Prepare() { MobileInputBuildScope.PrepareForNextLaunch(); }
    public static void Build()
    {
        PlayerSettings.Android.bundleVersionCode = int.Parse(Environment.GetEnvironmentVariable("DEPREM_PLAY_VERSION_CODE"));
        LearningAppBuilder.BuildGooglePlayInternal();
        AssetDatabase.SaveAssets();
    }
}
'@
    $helperDirectory = Join-Path $buildProject 'Assets/Editor'
    New-Item -ItemType Directory -Path $helperDirectory -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $helperDirectory 'GooglePlayBuildSession.cs'), $helper)
    $steps = if ($Resume) { @('Build') } else { @('Prepare','Build') }
    foreach ($step in $steps) {
        $state.stage = $step.ToLowerInvariant()
        $state | ConvertTo-Json | Set-Content (Join-Path $OutputDirectory 'build-state.json')
        $log = Join-Path $OutputDirectory ("unity-" + $step.ToLowerInvariant() + '.log')
        if (Test-Path -LiteralPath $log) { Copy-Item -LiteralPath $log -Destination ($log + ".$stamp.previous") }
        $arguments = @('-batchmode','-force-d3d11','-quit','-projectPath',('"' + $buildProject + '"'),'-buildTarget','Android','-executeMethod',"GooglePlayBuildSession.$step",'-logFile',('"' + $log + '"'))
        $process = Start-Process -FilePath $UnityPath -ArgumentList $arguments -WindowStyle Hidden -PassThru
        $state.unityProcessId = $process.Id
        $state | ConvertTo-Json | Set-Content (Join-Path $OutputDirectory 'build-state.json')
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "Unity $step failed ($($process.ExitCode)); inspect $log." }
    }
    if (!(Test-Path -LiteralPath $env:DEPREM_ANDROID_BUILD_PATH)) { throw 'Unity did not produce an AAB.' }
    $state.stage = 'built'
    $state.artifact = $env:DEPREM_ANDROID_BUILD_PATH
    $state.sha256 = (Get-FileHash -LiteralPath $state.artifact -Algorithm SHA256).Hash.ToLowerInvariant()
} catch {
    $state.stage = 'failed'
    $state.error = $_.Exception.Message
    throw
} finally {
    $state | ConvertTo-Json | Set-Content (Join-Path $OutputDirectory 'build-state.json')
    # Unity can include its environment in failure diagnostics. Never retain the password in logs.
    foreach ($logFile in Get-ChildItem -LiteralPath $OutputDirectory -File -Filter 'unity-*.log*') {
        $content = [IO.File]::ReadAllText($logFile.FullName)
        if ($content.Contains($env:DEPREM_ANDROID_KEYSTORE_PASSWORD) -or $content.Contains($env:DEPREM_ANDROID_KEY_PASSWORD)) {
            [IO.File]::WriteAllText($logFile.FullName, $content.Replace($env:DEPREM_ANDROID_KEYSTORE_PASSWORD, '[REDACTED]').Replace($env:DEPREM_ANDROID_KEY_PASSWORD, '[REDACTED]'))
        }
    }
    $gradleSigningFile = Join-Path $buildProject 'Library/Bee/Android/Prj/IL2CPP/Gradle/launcher/build.gradle'
    if (Test-Path -LiteralPath $gradleSigningFile) {
        $content = [IO.File]::ReadAllText($gradleSigningFile)
        [IO.File]::WriteAllText($gradleSigningFile, $content.Replace($env:DEPREM_ANDROID_KEYSTORE_PASSWORD, '[REDACTED]').Replace($env:DEPREM_ANDROID_KEY_PASSWORD, '[REDACTED]'))
    }
    foreach ($name in @('DEPREM_ANDROID_KEYSTORE_PASSWORD','DEPREM_ANDROID_KEY_PASSWORD','DEPREM_ANDROID_KEYSTORE_PATH','DEPREM_ANDROID_KEY_ALIAS','DEPREM_ANDROID_BUILD_PATH','DEPREM_ANDROID_WINDOWS_TRUST','DEPREM_PLAY_VERSION_CODE','DEPREM_ANDROID_SDK_PATH','DEPREM_ANDROID_NDK_PATH','DEPREM_ANDROID_JDK_PATH','DEPREM_ANDROID_GRADLE_PATH')) {
        if (!$externalKeystore -or $name -notin @('DEPREM_ANDROID_KEYSTORE_PASSWORD','DEPREM_ANDROID_KEY_PASSWORD','DEPREM_ANDROID_KEYSTORE_PATH','DEPREM_ANDROID_KEY_ALIAS')) {
            [Environment]::SetEnvironmentVariable($name, $null, 'Process')
        }
    }
}

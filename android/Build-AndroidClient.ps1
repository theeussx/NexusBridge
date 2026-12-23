param(
    [string]$Upstream = (Join-Path $PSScriptRoot '../usethatscreen'),
    [string]$OutputDirectory,
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
$pin = 'efb0a9dd5ffeceb108d8faa6efd2d60c3e54d45b'
$reference = (Resolve-Path -LiteralPath $Upstream).Path
if ((git -C $reference rev-parse HEAD) -ne $pin -or $LASTEXITCODE) {
    throw "O cliente Android exige o checkout Use That Screen $pin."
}
$work = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('nexus-android-' + [Guid]::NewGuid().ToString('N')))
$archive = Join-Path $work.FullName 'upstream.tar'
git -C $reference archive --format=tar --output=$archive $pin android tools/vectors.json LICENSE
if ($LASTEXITCODE) { throw 'Falha ao exportar os fontes do cliente Android.' }
tar -xf $archive -C $work.FullName
if ($LASTEXITCODE) { throw 'Falha ao extrair os fontes do cliente Android.' }

function Edit-Text([string]$Path, [Collections.IDictionary]$Replacements) {
    $original = [IO.File]::ReadAllText($Path)
    $content = $original.Replace("`r`n", "`n")
    foreach ($entry in $Replacements.GetEnumerator()) {
        $key = $entry.Key.Replace("`r`n", "`n")
        if (-not $content.Contains($key)) { throw "Trecho upstream não encontrado em $Path" }
        $content = $content.Replace($key, $entry.Value.Replace("`r`n", "`n"))
    }
    if ($original.Contains("`r`n")) { $content = $content.Replace("`n", "`r`n") }
    [IO.File]::WriteAllText($Path, $content)
}

$android = Join-Path $work.FullName 'android'
$main = Join-Path $android 'app/src/main'
$resources = Join-Path $main 'res'
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'branding/res') | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination $resources -Recurse -Force
}
foreach ($tree in @{ java = 'main'; test = 'test' }.GetEnumerator()) {
    $overlay = Join-Path $PSScriptRoot ("branding/" + $tree.Key)
    $destination = Join-Path $android ("app/src/" + $tree.Value + "/java")
    foreach ($file in Get-ChildItem -LiteralPath $overlay -File -Recurse) {
        $target = Join-Path $destination ([IO.Path]::GetRelativePath($overlay, $file.FullName))
        [IO.Directory]::CreateDirectory((Split-Path $target -Parent)) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $target
    }
}
$licenses = Join-Path $main 'assets/licenses'
[IO.Directory]::CreateDirectory($licenses) | Out-Null
Copy-Item -LiteralPath (Join-Path $work.FullName 'LICENSE') -Destination (Join-Path $licenses 'UseThatScreen-MIT.txt')
Edit-Text (Join-Path $android 'app/build.gradle.kts') ([ordered]@{
    'applicationId = "com.usethatscreen.client"' = 'applicationId = "com.nexusbridge.display"'
    'versionCode = 20' = 'versionCode = 2'
    'versionName = "0.2.10"' = 'versionName = "0.3.1"'
})
Edit-Text (Join-Path $resources 'values/strings.xml') ([ordered]@{
    'Start Use That Screen on your Mac or Windows PC. It finds this device on the same Wi-Fi, or over USB.' =
        'Connect a data cable, then find this device in Nexus Bridge on Windows to start the display.'
    'Pair over Wi-Fi first, then allow paired Android devices to connect in Use That Screen on Windows.' =
        'This mode requires a compatible computer host configured to receive Wi-Fi connections.'
    'Use That Screen' = 'Nexus Bridge'
})
Edit-Text (Join-Path $resources 'values/colors.xml') ([ordered]@{
    '#6A4FD8' = '#246757'
    '#CDBDFF' = '#72EAC4'
})

foreach ($theme in 'values/themes.xml', 'values-night/themes.xml') {
    Edit-Text (Join-Path $resources $theme) ([ordered]@{
        '<style name="Theme.UseThatScreen" parent="Theme.Material3.DayNight.NoActionBar">' = @'
<style name="Theme.UseThatScreen" parent="Theme.Material3.DayNight.NoActionBar">
        <item name="colorSurface">@color/nexus_surface</item>
        <item name="colorSurfaceVariant">@color/nexus_surface_variant</item>
        <item name="colorOnSurface">@color/nexus_on_surface</item>
        <item name="colorOnSurfaceVariant">@color/nexus_on_surface_variant</item>
        <item name="colorOutline">@color/nexus_outline</item>
        <item name="android:windowBackground">@color/nexus_surface</item>
'@
    })
    $path = Join-Path $resources $theme
    $text = [IO.File]::ReadAllText($path)
    foreach ($role in 'OnPrimary', 'PrimaryContainer', 'OnPrimaryContainer') {
        $keys = @{
            OnPrimary = 'nexus_on_primary'
            PrimaryContainer = 'nexus_primary_container'
            OnPrimaryContainer = 'nexus_on_primary_container'
        }
        $pattern = '(<item name="color' + $role + '">)[^<]+(</item>)'
        $text = [regex]::Replace($text, $pattern, ('$1@color/' + $keys[$role] + '$2'))
    }
    [IO.File]::WriteAllText($path, $text)
}
Edit-Text (Join-Path $resources 'layout/activity_main.xml') ([ordered]@{
    'app:menu="@menu/main"' = "app:logo=`"@drawable/nexus_logo_small`"`n        app:menu=`"@menu/main`""
    'android:padding="16dp"' = 'android:padding="20dp"'
    'style="?attr/materialCardViewFilledStyle"' = "style=`"?attr/materialCardViewFilledStyle`"`n                app:cardBackgroundColor=`"@color/nexus_surface_variant`""
})
Edit-Text (Join-Path $resources 'xml/settings.xml') ([ordered]@{
    '<PreferenceCategory app:title="@string/pref_cat_display" app:iconSpaceReserved="false">' = @'
<PreferenceCategory app:title="@string/pref_cat_display" app:iconSpaceReserved="false">
        <ListPreference
            app:defaultValue="fit"
            app:entries="@array/nexus_framing_entries"
            app:entryValues="@array/nexus_framing_values"
            app:iconSpaceReserved="false"
            app:key="nexus_framing"
            app:title="@string/pref_nexus_framing"
            app:useSimpleSummaryProvider="true" />
'@
})
$ui = Join-Path $main 'java/com/usethatscreen/client/ui'
Edit-Text (Join-Path $ui 'VideoLayout.kt') ([ordered]@{
    '    var zoomControls = false' = @'
    var zoomControls = false
    var framing = NexusFraming.FIT
        set(value) {
            if (field == value) return
            field = value
            requestLayout()
        }
'@
    @'
        val scale = minOf(width.toFloat() / streamWidth, height.toFloat() / streamHeight)
        val w = streamWidth * scale
        val h = streamHeight * scale
'@ = '        val (w, h) = framing.size(streamWidth, streamHeight, width, height)'
})
Edit-Text (Join-Path $ui 'StreamActivity.kt') ([ordered]@{
    'layout = VideoLayout(this)' = 'layout = VideoLayout(this).also { it.framing = settings.nexusFraming }'
    '        session?.attachCursor(cursor)' = "        layout.framing = settings.nexusFraming`n        session?.attachCursor(cursor)"
})

Push-Location $android
try {
    $tasks = @(":app:assemble$Configuration")
    if ($Test) { $tasks += ':app:testDebugUnitTest' }
    & .\gradlew.bat --no-daemon @tasks | Out-Host
    if ($LASTEXITCODE) { throw "O Gradle encerrou com código $LASTEXITCODE." }
    $apkFolder = Join-Path $android ('app/build/outputs/apk/' + $Configuration.ToLowerInvariant())
    $apk = @(Get-ChildItem -LiteralPath $apkFolder -Filter '*.apk' -File)
    if ($apk.Count -ne 1) { throw 'Era esperado um APK no output do Gradle.' }
    if ($Configuration -eq 'Release' -and $apk[0].Name -match '-unsigned\.apk$') {
        throw 'Configure a assinatura Android antes de gerar um APK Release distribuível.'
    }
    if (-not $OutputDirectory) { $OutputDirectory = Join-Path $work.FullName 'output' }
    [IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
    $name = if ($Configuration -eq 'Debug') { 'NexusBridge-Android-preview.apk' } else { 'NexusBridge-Android.apk' }
    $target = Join-Path $OutputDirectory $name
    [IO.File]::Copy($apk[0].FullName, $target, $false)
    Get-Item -LiteralPath $target | Select-Object -ExpandProperty FullName
} finally { Pop-Location }

param([Parameter(Mandatory)][string]$Worker, [Parameter(Mandatory)][string]$VirtualCamera)
$ErrorActionPreference = 'Stop'
$utf8 = [Text.UTF8Encoding]::new($false)

function Read-Source($file) { [IO.File]::ReadAllText($file).Replace("`r`n", "`n") }
function Update-Source([string]$text, [string]$old, [string]$new) {
    if (-not $text.Contains($old)) { throw "O trecho esperado do upstream mudou: $old" }
    $text.Replace($old, $new)
}
function Remove-Block([string]$text, [string]$pattern) {
    if (-not [regex]::IsMatch($text, $pattern)) { throw "Bloco do upstream ausente: $pattern" }
    [regex]::Replace($text, $pattern, '')
}

# Keep the audited Windows render path. The download, setup, and helper launch paths are out of scope.
$path = Join-Path $Worker 'src/vmic.rs'
$text = Read-Source $path
$text = Remove-Block $text '(?m)^#\[cfg\(target_arch = "x86_64"\)\]\nmod vbcable;\n'
$text = Remove-Block $text '(?m)^use (?:std::os::windows::process::CommandExt|std::process::Command|crate::platform|windows::Win32::UI::Shell::ShellExecuteW|windows::Win32::UI::WindowsAndMessaging::SW_SHOWNORMAL);\n'
$text = Update-Source $text 'PCWSTR, PWSTR, w};' 'PCWSTR, PWSTR};'
$text = Remove-Block $text '(?s)pub fn install\(.*?(?=impl VmicError)'
$text = Update-Source $text 'use std::sync::{Arc, Mutex, mpsc};' "use std::sync::atomic::{AtomicBool, Ordering};`nuse std::sync::{Arc, Mutex, mpsc};"
$text = Update-Source $text '    thread: Option<JoinHandle<()>>,' "    thread: Option<JoinHandle<()>>,`n    rendered: Arc<AtomicBool>,"
$text = Update-Source $text '        let worker_stop = stop.clone();' "        let worker_stop = stop.clone();`n        let rendered = Arc::new(AtomicBool::new(false));`n        let worker_rendered = rendered.clone();"
$text = Update-Source $text 'stream.render(&worker_stop, &bus)' 'stream.render(&worker_stop, &bus, &worker_rendered)'
$text = Update-Source $text 'thread: Some(thread) })' 'thread: Some(thread), rendered })'
$text = Update-Source $text "            .recv()`n            .map_err" "            .recv_timeout(std::time::Duration::from_secs(4))`n            .map_err"
$text = Update-Source $text "                let _ = thread.join();`n                Err(err)" "                let _ = unsafe { SetEvent(handle(&stop)) };`n                if thread.is_finished() { let _ = thread.join(); }`n                Err(err)"
$text = Update-Source $text '    pub fn close(self) {}' "    pub fn has_rendered_pcm(&self) -> bool { self.rendered.load(Ordering::Acquire) }`n    pub fn close(self) {}"
$text = Update-Source $text 'bus: &AudioBus) -> windows::core::Result<()> {' 'bus: &AudioBus, rendered: &AtomicBool) -> windows::core::Result<()> {'
$text = Update-Source $text '                    bus.pull_mono_f32(' '                    let phone_samples = bus.pull_mono_f32('
$text = Update-Source $text '                    self.render.ReleaseBuffer(available, 0)?;' "                    self.render.ReleaseBuffer(available, 0)?;`n                    if phone_samples { rendered.store(true, Ordering::Release); }"
$text = Update-Source $text '    let app_name = paired.map_or_else(|| fallback.to_owned(), |capture| capture.name.clone());' @'
    if kind == CableKind::VbCable && paired.is_none() {
        return None;
    }
    let app_name = paired.map_or_else(|| fallback.to_owned(), |capture| capture.name.clone());
'@
# These upstream tests assert the old fallback behavior and test optional cable variants.
$text = Remove-Block $text '(?s)\n#\[cfg\(test\)\]\nmod tests.*\z'
[IO.File]::WriteAllText($path, "// Adaptado por Nexus Bridge: inventário, escrita WASAPI e confirmação de PCM.`n" + $text, $utf8)

$path = Join-Path $Worker 'src/audio.rs'
$text = Read-Source $path
$text = Update-Source $text 'fn render(&mut self, out: &mut [f32], queued: u32, latency_ms: f32) {' 'fn render(&mut self, out: &mut [f32], queued: u32, latency_ms: f32) -> bool {'
$text = Update-Source $text '        for dst in out {' "        let mut sourced = false;`n        for dst in out {"
$text = Update-Source $text '            let sample = if self.playing' "            sourced |= self.playing;`n            let sample = if self.playing"
$text = Update-Source $text '        self.stats.limiting = self.limiter.hot_frames > 0;' "        self.stats.limiting = self.limiter.hot_frames > 0;`n        sourced"
$old = "out_latency_ms: f32) {`n        if out.is_empty() {`n            return;"
$new = "out_latency_ms: f32) -> bool {`n        if out.is_empty() {`n            return false;"
$text = Update-Source $text $old $new
$text = Update-Source $text '        buffer.render(out, device_queued_frames, out_latency_ms);' '        let sourced = buffer.render(out, device_queued_frames, out_latency_ms);'
$text = Update-Source $text "    }`n`n    pub fn stats" "        sourced`n    }`n`n    pub fn stats"
[IO.File]::WriteAllText($path, "// Adaptado por Nexus Bridge: indica se o buffer incluiu amostras do telefone.`n" + $text, $utf8)

$path = Join-Path $Worker 'src/frame.rs'
$text = Read-Source $path
$text = Remove-Block $text '(?s)    #\[test\]\n    fn plugcam_output_sizes_are_even\(.*?(?=    #\[test\]\n    fn nv12_matches_bgr_for_every_turn)'
[IO.File]::WriteAllText($path, "// Adaptado por Nexus Bridge: casos dependentes das preferências Tauri ficaram no upstream.`n" + $text, $utf8)

foreach ($name in 'softcam/softcam.cpp','softcam/softcam.vcxproj','softcamcore/DShowSoftcam.cpp','softcamcore/FrameBuffer.cpp') {
    $path = Join-Path $VirtualCamera "src/$name"
    $text = (Read-Source $path).Replace('Plugcam Camera','Nexus Bridge Camera').Replace('plugcam_cam','NexusCamera')
    if ($name -eq 'softcam/softcam.cpp') {
        $text = Update-Source $text '{518D4949-2206-4A92-B74A-6CF1C7348605}' '{419E54BE-FEA1-4D6C-8FDD-588125616B67}'
        $text = Update-Source $text '0x518d4949, 0x2206, 0x4a92, 0xb7, 0x4a, 0x6c, 0xf1, 0xc7, 0x34, 0x86, 0x05' '0x419e54be, 0xfea1, 0x4d6c, 0x8f, 0xdd, 0x58, 0x81, 0x25, 0x61, 0x6b, 0x67'
        $text = Update-Source $text '    return softcam::sender::SendFrame(camera, image_bits);' '    (void)softcam::sender::SendFrame(camera, image_bits);'
        $text += "`nextern `"C`" bool scNexusPublishFrame(scCamera camera, const void* bits)`n{`n    return softcam::sender::SendFrame(camera, bits);`n}`n"
    }
    if ($name -eq 'softcamcore/FrameBuffer.cpp') {
        $text = Update-Source $text 'std::lock_guard<NamedMutex> lock(fb.m_mutex);' "if (!fb.m_mutex.try_lock_for_frame()) return FrameBuffer(NamedMutexName);`n        std::lock_guard<NamedMutex> lock(fb.m_mutex, std::adopt_lock);"
        $text = Update-Source $text "bool FrameBuffer::connected() const`n{`n    std::lock_guard<NamedMutex> lock(m_mutex);" "bool FrameBuffer::connected() const`n{`n    if (!m_mutex.try_lock_for_frame()) return false;`n    std::lock_guard<NamedMutex> lock(m_mutex, std::adopt_lock);"
        $text = Update-Source $text "        std::lock_guard<NamedMutex> lock(m_mutex);`n        header()->m_is_active = 0;" "        if (m_mutex.try_lock_for_frame()) {`n            std::lock_guard<NamedMutex> lock(m_mutex, std::adopt_lock);`n            header()->m_is_active = 0;`n        }"
        $text = Update-Source $text "void FrameBuffer::write(const void* image_bits)`n{`n    if (!m_shmem) return;`n    uint64_t next;`n    {`n        std::lock_guard<NamedMutex> lock(m_mutex);" "bool FrameBuffer::write(const void* image_bits)`n{`n    if (!m_shmem || !m_mutex.try_lock_for_frame()) return false;`n    uint64_t next;`n    {`n        std::lock_guard<NamedMutex> lock(m_mutex, std::adopt_lock);"
        $text = Update-Source $text "    if (m_events) SetEvent(m_events->e[next & 1]);`n}" "    if (m_events) SetEvent(m_events->e[next & 1]);`n    return true;`n}"
        $text = Update-Source $text "                std::lock_guard<NamedMutex> lock(mutex);`n                frame->m_watchdog_sender_heartbeat" "                if (!mutex.try_lock_for_frame()) return;`n                std::lock_guard<NamedMutex> lock(mutex, std::adopt_lock);`n                frame->m_watchdog_sender_heartbeat"
        $text = Update-Source $text "                std::lock_guard<NamedMutex> lock(mutex);`n                return frame->m_watchdog_receiver_heartbeat;" "                if (!mutex.try_lock_for_frame()) return uint8_t{};`n                std::lock_guard<NamedMutex> lock(mutex, std::adopt_lock);`n                return frame->m_watchdog_receiver_heartbeat;"
    }
    [IO.File]::WriteAllText($path, $text, $utf8)
}

$edits = @(
    @{ Path = 'softcam/softcam.def'; Old = '            scIsConnected'; New = "            scIsConnected`n            scNexusPublishFrame" },
    @{ Path = 'softcamcore/FrameBuffer.h'; Old = 'void            write('; New = 'bool            write(' },
    @{ Path = 'softcamcore/Misc.h'; Old = '    void        unlock();'; New = "    bool        try_lock_for_frame() const;`n    void        unlock();" },
    @{ Path = 'softcamcore/Misc.cpp'; Old = 'void NamedMutex::unlock()'; New = "bool NamedMutex::try_lock_for_frame() const`n{`n    const auto result = WaitForSingleObject(m_handle.get(), 100);`n    return result == WAIT_OBJECT_0 || result == WAIT_ABANDONED;`n}`n`nvoid NamedMutex::unlock()" },
    @{ Path = 'softcamcore/SenderAPI.h'; Old = 'void            SendFrame('; New = 'bool            SendFrame(' },
    @{ Path = 'softcamcore/SenderAPI.cpp'; Old = 'void            SendFrame('; New = 'bool            SendFrame(' },
    @{ Path = 'softcamcore/SenderAPI.cpp'; Old = "        target->m_frame_buffer.write(image_bits);`n    }`n}"; New = "        return target->m_frame_buffer.write(image_bits);`n    }`n    return false;`n}" }
)
foreach ($edit in $edits) {
    $path = Join-Path $VirtualCamera "src/$($edit.Path)"
    $text = Update-Source (Read-Source $path) $edit.Old $edit.New
    [IO.File]::WriteAllText($path, $text, $utf8)
}

// DirectShow sender ABI adapted from Plugcam vcam.rs, Apache-2.0.
use std::{ffi::c_void, path::Path, ptr::NonNull, sync::atomic::{AtomicBool, Ordering}, time::{Duration, Instant}};
use libloading::Library;

type Delete = unsafe extern "C" fn(*mut c_void);
type Send = unsafe extern "C" fn(*mut c_void, *const u8) -> bool;
type Connected = unsafe extern "C" fn(*mut c_void) -> bool;

pub struct Camera {
    handle: NonNull<c_void>,
    bytes: usize,
    delete: Delete,
    send: Send,
    connected: Connected,
    _library: Library,
}

impl Camera {
    pub fn open(path: &Path, width: u32, height: u32, stop: &AtomicBool) -> Result<Self, &'static str> {
        if !path.is_absolute() || !width.is_multiple_of(4) || !height.is_multiple_of(4) ||
            !(4..=3840).contains(&width) || !(4..=2160).contains(&height) {
            return Err("Formato ou caminho da câmera Nexus inválido.");
        }
        // The configured DLL is a trusted local build of the Nexus Softcam fork.
        unsafe {
            let library = Library::new(path).map_err(|_| "Não foi possível carregar NexusCamera.dll x64.")?;
            let abi_error = |_| "A DLL não tem a interface Softcam esperada.";
            let create = *library.get::<unsafe extern "C" fn(i32, i32, f32) -> *mut c_void>(b"scCreateCamera\0").map_err(abi_error)?;
            let delete = *library.get(b"scDeleteCamera\0").map_err(abi_error)?;
            let send = *library.get(b"scNexusPublishFrame\0").map_err(abi_error)?;
            let connected = *library.get(b"scIsConnected\0").map_err(abi_error)?;
            let deadline = Instant::now() + Duration::from_secs(2);
            let handle = loop {
                if stop.load(Ordering::Acquire) || Instant::now() >= deadline {
                    return Err("O publicador DirectShow está ocupado ou indisponível.");
                }
                if let Some(handle) = NonNull::new(create(width as i32, height as i32, 0.0)) {
                    break handle;
                }
                std::thread::sleep(Duration::from_millis(70));
            };
            Ok(Self { handle, bytes: width as usize * height as usize * 3, delete, send, connected, _library: library })
        }
    }

    pub fn publish(&self, frame: &[u8]) -> bool {
        if frame.len() != self.bytes {
            return false;
        }
        unsafe { (self.send)(self.handle.as_ptr(), frame.as_ptr()) }
    }

    pub fn has_receiver(&self) -> bool {
        unsafe { (self.connected)(self.handle.as_ptr()) }
    }
}

impl Drop for Camera {
    fn drop(&mut self) {
        unsafe { (self.delete)(self.handle.as_ptr()); }
    }
}

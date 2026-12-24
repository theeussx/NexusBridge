// Scrcpy socket layout and media handling follow Plugcam 4.1's server.rs and pipeline.rs.
use std::io::{self, Read};
use std::net::{Ipv4Addr, Shutdown, SocketAddr, TcpStream};
use std::path::Path;
use std::sync::{Arc, atomic::{AtomicBool, Ordering}};
use std::time::{Duration, Instant};

use serde_json::json;
use crate::{audio::{AudioBus, MeterSlot}, camera::Camera, decode::VideoDecoder, event,
    frame::FrameConverter, microphone as cable, scrcpy::protocol::{self, AudioHeader, Codec, PacketHead}, vmic::VirtualMic};

const TICK: Duration = Duration::from_millis(200);
const START: Duration = Duration::from_secs(10);
const STALL: Duration = Duration::from_secs(8);

fn connect(endpoint: &SocketAddr) -> io::Result<TcpStream> {
    let socket = TcpStream::connect_timeout(endpoint, TICK)?;
    socket.set_read_timeout(Some(TICK))?;
    socket.set_nodelay(true)?;
    Ok(socket)
}

pub fn attach(port: u16, video: bool, audio: bool, stop: &AtomicBool)
    -> Result<(Option<TcpStream>, Option<TcpStream>), &'static str> {
    let endpoint = SocketAddr::from((Ipv4Addr::LOCALHOST, port));
    let deadline = Instant::now() + START;
    let first = loop {
        if stop.load(Ordering::Acquire) || Instant::now() >= deadline {
            return Err("O scrcpy 4.1 não respondeu no encaminhamento USB.");
        }
        if let Ok(mut socket) = connect(&endpoint) {
            let mut dummy = [1];
            if socket.read_exact(&mut dummy).is_ok() && dummy[0] == 0 {
                break socket;
            }
        }
        std::thread::sleep(Duration::from_millis(75));
    };
    let second = if video && audio {
        Some(connect(&endpoint).map_err(|_| "O socket de microfone do scrcpy não abriu.")?)
    } else { None };
    let mut first = first;
    let _ = protocol::read_device_name(&mut TimedRead(&mut first, stop))
        .map_err(|_| "O scrcpy não entregou os metadados esperados.")?;
    Ok(if video { (Some(first), second) } else { (None, Some(first)) })
}

// Retry timeouts INSIDE each read so a partial header cannot lose packet alignment.
struct TimedRead<'a>(&'a mut TcpStream, &'a AtomicBool);
impl Read for TimedRead<'_> {
    fn read(&mut self, into: &mut [u8]) -> io::Result<usize> {
        let now = Instant::now();
        while !self.1.load(Ordering::Acquire) && now.elapsed() < STALL {
            match self.0.read(into) {
                Err(error) if matches!(error.kind(), io::ErrorKind::WouldBlock | io::ErrorKind::TimedOut) => {}
                result => return result,
            }
        }
        Err(io::ErrorKind::TimedOut.into())
    }
}

fn end(stop: &AtomicBool, detail: &'static str) -> Result<(), &'static str> {
    if stop.load(Ordering::Acquire) { Ok(()) } else { Err(detail) }
}

pub fn video(mut socket: TcpStream, dll: &Path, stop: &AtomicBool) -> Result<(), &'static str> {
    let mut reader = TimedRead(&mut socket, stop);
    let codec = protocol::read_codec_id(&mut reader).map_err(|_| "Cabeçalho de câmera ausente.")?;
    if codec != Codec::H264.id() { return Err("Codec de câmera inesperado."); }
    event(json!({"event":"capturing","engine":"camera"}));
    let mut bytes = Vec::new();
    let mut decoder: Option<VideoDecoder> = None;
    let mut output: Option<(Camera, FrameConverter)> = None;
    let mut failed = false;
    let mut dimensions = (0, 0);
    let mut frames = 0u32;
    let mut period = Instant::now();
    let mut first = true;
    let mut last_publish = Instant::now();
    while let Ok(packet) = protocol::read_packet_into(&mut reader, &mut bytes) {
        // Keep draining after an endpoint failure so its socket doesn't stop the Android server.
        if failed { continue; }
        let result = match packet {
            PacketHead::Session { width, height } => {
                let (w, h) = (width & !3, height & !3);
                dimensions = (w, h);
                if !(4..=3840).contains(&w) || !(4..=2160).contains(&h) { Err("Resolução de câmera inesperada.") }
                else {
                    output = None; // Drop the old sender before acquiring the new mapping.
                    first = true;
                    Camera::open(dll, w, h, stop).and_then(|camera| {
                        let next = VideoDecoder::new(Codec::H264, width, height)
                            .map_err(|_| "O decoder H.264 do Windows não abriu.")?;
                        output = Some((camera, FrameConverter::new(w, h)));
                        decoder = Some(next);
                        last_publish = Instant::now();
                        event(json!({"event":"endpoint","engine":"camera"}));
                        Ok(())
                    })
                }
            }
            PacketHead::Config => {
                decoder.as_mut().map_or(Ok(()), |decoder| decoder.decode(&bytes, 0, &mut |_| {})
                    .map_err(|_| "O decoder rejeitou a configuração de vídeo."))
            }
            PacketHead::Frame { pts_us, .. } => {
                if let (Some(decoder), Some((camera, converter))) = (&mut decoder, &mut output) {
                    decoder.decode(&bytes, pts_us, &mut |picture| {
                    if let Ok(bgr) = converter.convert(picture) && camera.publish(bgr) {
                        last_publish = Instant::now();
                        frames = frames.saturating_add(1);
                        if first || period.elapsed() >= Duration::from_secs(1) {
                            let fps = (!first).then(|| frames as f64 / period.elapsed().as_secs_f64());
                            event(json!({"event":"published","engine":"camera","width":dimensions.0,
                                "height":dimensions.1,"fps":fps,"consumer":camera.has_receiver()}));
                            first = false;
                            frames = 0;
                            period = Instant::now();
                        }
                    }
                    }).map_err(|_| "O decoder rejeitou um quadro de câmera.")
                } else { Ok(()) }
            }
        };
        if let Some(error) = result.err().or_else(||
            (last_publish.elapsed() >= STALL).then_some("A câmera ficou sem publicar quadros válidos.")) {
            failed = true;
            output = None;
            decoder = None;
            event(json!({"event":"endpoint-failed","engine":"camera","detail":error}));
        }
    }
    let _ = socket.shutdown(Shutdown::Both);
    end(stop, "O fluxo da câmera Android parou de responder.")
}

pub fn microphone(mut socket: TcpStream, bus: Arc<AudioBus>, meter: Arc<MeterSlot>, stop: &AtomicBool)
    -> Result<(), &'static str> {
    let mut reader = TimedRead(&mut socket, stop);
    if protocol::read_audio_header(&mut reader) != AudioHeader::Raw {
        return Err("O Android não disponibilizou microfone PCM.");
    }
    event(json!({"event":"capturing","engine":"audio"}));
    let mut endpoint = match cable().ok_or(crate::vmic::VmicError::NotFound)
        .and_then(|device| VirtualMic::open(Some(&device.id), bus.clone())) {
        Ok(endpoint) => {
            event(json!({"event":"endpoint","engine":"audio"}));
            Some(endpoint)
        }
        Err(error) => {
            let detail = match error {
                crate::vmic::VmicError::Busy { .. } => "CABLE Input está em uso por outro aplicativo.",
                crate::vmic::VmicError::NotFound | crate::vmic::VmicError::Gone =>
                    "CABLE Input indisponível. Confira o par VB-CABLE.",
                _ => "O WASAPI não abriu CABLE Input.",
            };
            event(json!({"event":"endpoint-failed","engine":"audio","detail":detail}));
            None
        }
    };
    let mut bytes = Vec::new();
    let mut first = true;
    let mut period = Instant::now();
    while let Ok(packet) = protocol::read_packet_into(&mut reader, &mut bytes) {
        if endpoint.as_ref().is_some_and(|mic| mic.lost().is_some()) {
            endpoint = None;
            event(json!({"event":"endpoint-failed","engine":"audio","detail":"O endpoint WASAPI foi desconectado."}));
        }
        if let (Some(mic), PacketHead::Frame { pts_us, .. }) = (&endpoint, packet) {
            if bytes.is_empty() || !bytes.len().is_multiple_of(4) { continue; }
            bus.push_stereo_s16(&bytes, pts_us);
            if (first || period.elapsed() >= Duration::from_millis(250)) && mic.has_rendered_pcm() {
                if let Some(level) = meter.take(Duration::ZERO) {
                    event(json!({"event":"published","engine":"audio","level":level.rms,"limiting":level.hot}));
                    period = Instant::now();
                    first = false;
                }
            }
        }
    }
    let _ = socket.shutdown(Shutdown::Both);
    end(stop, "O fluxo de microfone Android parou de responder.")
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::{io::Write, net::TcpListener};

    #[test]
    fn one_forward_connects_video_and_pcm_in_order() {
        let server = TcpListener::bind((Ipv4Addr::LOCALHOST, 0)).unwrap();
        let port = server.local_addr().unwrap().port();
        let peer = std::thread::spawn(move || {
            let (mut video, _) = server.accept().unwrap();
            video.write_all(&[0; 65]).unwrap();
            video.write_all(b"h264").unwrap();
            let (mut audio, _) = server.accept().unwrap();
            audio.write_all(b"\0raw").unwrap();
        });
        let stop = AtomicBool::new(false);
        let (video, audio) = attach(port, true, true, &stop).unwrap();
        assert_eq!(protocol::read_codec_id(&mut video.unwrap()).unwrap(), Codec::H264.id());
        assert_eq!(protocol::read_audio_header(&mut audio.unwrap()), AudioHeader::Raw);
        peer.join().unwrap();
    }

    #[test]
    fn a_cancelled_attach_does_not_open_a_socket() {
        assert!(attach(9, true, false, &AtomicBool::new(true)).is_err());
    }
}

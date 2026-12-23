use std::io::{self, BufRead};
use std::path::{Path, PathBuf};
use std::sync::{Arc, atomic::{AtomicBool, Ordering}};
use serde_json::{Value, json};

// Imported modules intentionally retain upstream APIs used by its full application and tests.
#[allow(dead_code)]
mod audio;
mod camera;
mod capture;
#[allow(dead_code)]
mod decode;
#[allow(dead_code)]
mod frame;
#[allow(dead_code)]
mod vmic;
mod scrcpy {
    #[allow(dead_code)]
    pub mod protocol;
}

fn event(value: Value) {
    println!("{value}");
}

fn microphone() -> Option<vmic::MicDevice> {
    vmic::devices().into_iter().find(|d| d.kind == vmic::CableKind::VbCable &&
        d.name.split(" (").next() == Some("CABLE Input"))
}

fn main() -> std::process::ExitCode {
    match execute() {
        Ok(()) => std::process::ExitCode::SUCCESS,
        Err(error) => {
            // Errors surfaced across the control channel contain no peer name, device ID or path.
            event(json!({"event":"capture-error","detail": error.to_string()}));
            std::process::ExitCode::FAILURE
        }
    }
}

fn execute() -> Result<(), Box<dyn std::error::Error>> {
    let args: Vec<_> = std::env::args_os().skip(1).collect();
    if args.len() == 1 && args[0] == "probe" {
        event(json!({"event":"inventory","microphone":microphone().is_some()}));
        return Ok(());
    }
    if args.len() != 6 || args[0] != "run" {
        return Err("Contrato do worker inválido.".into());
    }
    let port = args[1].to_str().ok_or("Porta inválida.")?.parse::<u16>()?;
    let video = args[2] == "camera";
    let audio = args[3] == "microphone";
    if port == 0 || (!video && !audio) || !matches!(args[2].to_str(), Some("camera" | "off")) ||
        !matches!(args[3].to_str(), Some("microphone" | "off")) {
        return Err("Seleção de captura inválida.".into());
    }
    let dll = PathBuf::from(&args[4]);
    let initial_gain = args[5].to_str().ok_or("Ganho inválido.")?.parse::<u16>()?;
    let meter = audio::MeterSlot::new();
    meter.set_enabled(true);
    let bus = audio::AudioBus::new(meter.clone());
    bus.set_gain(initial_gain);
    let stop = Arc::new(AtomicBool::new(false));
    let control_stop = stop.clone();
    let control_bus = bus.clone();
    std::thread::spawn(move || {
        for line in io::stdin().lock().lines().map_while(Result::ok) {
            let Ok(message) = serde_json::from_str::<Value>(&line) else { continue };
            if message["protocol"] != 1 { continue; }
            match message["command"].as_str() {
                Some("stop") => break,
                Some("gain") => {
                    if let Some(gain) = message["value"].as_u64().filter(|value| *value <= 200) {
                        control_bus.set_gain(gain as u16);
                    }
                }
                _ => {}
            }
        }
        control_stop.store(true, Ordering::Release);
    });
    let (video_socket, audio_socket) = capture::attach(port, video, audio, &stop)?;
    event(json!({"protocol":1,"state":"ready"}));
    std::thread::scope(|threads| {
        if let Some(socket) = video_socket {
            let stop = stop.clone();
            let dll = &dll;
            threads.spawn(move || {
                if let Err(detail) = capture::video(socket, Path::new(dll), &stop) {
                    event(json!({"event":"failed","engine":"camera","detail":detail}));
                }
            });
        }
        if let Some(socket) = audio_socket {
            let stop = stop.clone();
            threads.spawn(move || {
                if let Err(detail) = capture::microphone(socket, bus, meter, &stop) {
                    event(json!({"event":"failed","engine":"audio","detail":detail}));
                }
            });
        }
    });
    if !stop.load(Ordering::Acquire) {
        return Err("As conexões de captura encerraram.".into());
    }
    Ok(())
}

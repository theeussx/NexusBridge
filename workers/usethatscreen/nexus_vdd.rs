//! Temporary ownership of one explicitly selected MttVDD output.
use super::wide;
use anyhow::{bail, ensure, Context, Result};
use serde::{Deserialize, Serialize};
use std::fs::{self, File, OpenOptions};
use std::io::{ErrorKind, Write};
use std::path::{Path, PathBuf};
use std::time::{Duration, Instant};
use windows::Win32::Devices::Display::*;
use windows::Win32::Foundation::{ERROR_INSUFFICIENT_BUFFER, ERROR_SUCCESS, POINTL};

const ACTIVE: u32 = 1;
const NO_MODE: u32 = u32::MAX;

struct Topology {
    paths: Vec<DISPLAYCONFIG_PATH_INFO>,
    modes: Vec<DISPLAYCONFIG_MODE_INFO>,
}

impl Topology {
    fn query(flags: QUERY_DISPLAY_CONFIG_FLAGS) -> Result<Self> {
        for _ in 0..3 {
            let (mut paths, mut modes) = (0, 0);
            let status = unsafe { GetDisplayConfigBufferSizes(flags, &mut paths, &mut modes) };
            ensure!(status == ERROR_SUCCESS, "GetDisplayConfigBufferSizes: {}", status.0);
            let mut topology = Self {
                paths: vec![DISPLAYCONFIG_PATH_INFO::default(); paths as usize],
                modes: vec![DISPLAYCONFIG_MODE_INFO::default(); modes as usize],
            };
            let mut saved_topology = DISPLAYCONFIG_TOPOLOGY_ID::default();
            let saved_topology = (flags == QDC_DATABASE_CURRENT).then_some(&mut saved_topology as *mut _);
            let status = unsafe {
                QueryDisplayConfig(flags, &mut paths, topology.paths.as_mut_ptr(), &mut modes,
                    topology.modes.as_mut_ptr(), saved_topology)
            };
            if status == ERROR_INSUFFICIENT_BUFFER {
                continue;
            }
            ensure!(status == ERROR_SUCCESS, "QueryDisplayConfig: {}", status.0);
            topology.paths.truncate(paths as usize);
            topology.modes.truncate(modes as usize);
            return Ok(topology);
        }
        bail!("A topologia de vídeo mudou durante a consulta.")
    }

    fn source_mode(&self, path: &DISPLAYCONFIG_PATH_INFO) -> Result<DISPLAYCONFIG_SOURCE_MODE> {
        let index = unsafe { path.sourceInfo.Anonymous.modeInfoIdx } as usize;
        let mode = self.modes.get(index).context("Modo da saída virtual indisponível.")?;
        ensure!(mode.infoType == DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE,
            "O modo da saída virtual tem tipo inesperado.");
        Ok(unsafe { mode.Anonymous.sourceMode })
    }

    fn apply(&self, persist: bool) -> Result<()> {
        let mut paths = self.paths.clone();
        let mut modes = Vec::new();
        let mut remap = vec![None; self.modes.len()];
        for path in &mut paths {
            let mut compact = |index: u32| -> Result<u32> {
                if index == NO_MODE {
                    return Ok(NO_MODE);
                }
                let entry = remap.get_mut(index as usize).context("Índice de modo inválido.")?;
                Ok(*entry.get_or_insert_with(|| {
                    modes.push(self.modes[index as usize]);
                    (modes.len() - 1) as u32
                }))
            };
            unsafe {
                path.sourceInfo.Anonymous.modeInfoIdx = compact(path.sourceInfo.Anonymous.modeInfoIdx)?;
                path.targetInfo.Anonymous.modeInfoIdx = compact(path.targetInfo.Anonymous.modeInfoIdx)?;
            }
        }
        let apply = if persist { SDC_APPLY | SDC_SAVE_TO_DATABASE } else { SDC_APPLY };
        for action in [SDC_VALIDATE, apply] {
            let status = unsafe { SetDisplayConfig(Some(&paths), Some(&modes),
                SDC_USE_SUPPLIED_DISPLAY_CONFIG | action) };
            ensure!(status == 0, "SetDisplayConfig ({}): {status}", action.0);
        }
        Ok(())
    }
}

fn target_identity(path: &DISPLAYCONFIG_PATH_INFO) -> Option<String> {
    let mut name = DISPLAYCONFIG_TARGET_DEVICE_NAME::default();
    name.header.r#type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
    name.header.size = size_of::<DISPLAYCONFIG_TARGET_DEVICE_NAME>() as u32;
    name.header.adapterId = path.targetInfo.adapterId;
    name.header.id = path.targetInfo.id;
    if unsafe { DisplayConfigGetDeviceInfo(&mut name.header) } != 0 {
        return None;
    }
    let identity = wide(&name.monitorDevicePath).to_ascii_uppercase();
    identity.contains("#MTT1337#").then_some(identity)
}

fn same_source(left: &DISPLAYCONFIG_PATH_INFO, right: &DISPLAYCONFIG_PATH_INFO) -> bool {
    left.sourceInfo.id == right.sourceInfo.id && left.sourceInfo.adapterId == right.sourceInfo.adapterId
}

fn extended_mode(topology: &Topology, path: &DISPLAYCONFIG_PATH_INFO) -> Result<DISPLAYCONFIG_SOURCE_MODE> {
    let mode = topology.source_mode(path)?;
    ensure!(mode.position.x != 0 || mode.position.y != 0, "O monitor virtual está como monitor principal.");
    ensure!(topology.paths.iter().filter(|other| same_source(path, other)).count() == 1,
        "O monitor virtual está duplicando outra saída.");
    ensure!(has_physical_primary(topology), "Mantenha um monitor físico como monitor principal.");
    Ok(mode)
}

fn has_physical_primary(topology: &Topology) -> bool {
    topology.paths.iter().any(|other| !matches!(other.targetInfo.outputTechnology, DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_VIRTUAL
            | DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_WIRED | DISPLAYCONFIG_OUTPUT_TECHNOLOGY_MIRACAST)
        && topology.source_mode(other).is_ok_and(|source| source.position.x == 0 && source.position.y == 0))
}

#[derive(Deserialize, Serialize)]
struct SavedOutput {
    identity: String,
    owner: Option<String>,
    #[serde(default)]
    keep_detached: bool,
    width: u32,
    height: u32,
    x: i32,
    y: i32,
    format: i32,
    rotation: i32,
    scaling: i32,
    refresh: (u32, u32),
    scan_order: i32,
}

impl SavedOutput {
    fn capture(identity: String, path: &DISPLAYCONFIG_PATH_INFO, mode: DISPLAYCONFIG_SOURCE_MODE) -> Self {
        Self { identity, owner: None, keep_detached: false, width: mode.width, height: mode.height,
            x: mode.position.x, y: mode.position.y, format: mode.pixelFormat.0,
            rotation: path.targetInfo.rotation.0, scaling: path.targetInfo.scaling.0,
            refresh: (path.targetInfo.refreshRate.Numerator, path.targetInfo.refreshRate.Denominator),
            scan_order: path.targetInfo.scanLineOrdering.0 }
    }

    fn attach(&self, mut topology: Topology, persist: bool) -> Result<()> {
        let candidates = Topology::query(QDC_ALL_PATHS)?;
        let mut path = candidates.paths.into_iter().find(|path| path.targetInfo.targetAvailable.as_bool()
            && target_identity(path).as_deref() == Some(&self.identity)
            && !topology.paths.iter().any(|other| same_source(path, other)))
            .context("A saída MttVDD registrada está indisponível. Confira a configuração de tela do Windows.")?;
        path.flags |= ACTIVE;
        path.sourceInfo.Anonymous.modeInfoIdx = topology.modes.len() as u32;
        path.targetInfo.Anonymous.modeInfoIdx = NO_MODE;
        path.targetInfo.rotation = DISPLAYCONFIG_ROTATION(self.rotation);
        path.targetInfo.scaling = DISPLAYCONFIG_SCALING(self.scaling);
        path.targetInfo.refreshRate = DISPLAYCONFIG_RATIONAL { Numerator: self.refresh.0, Denominator: self.refresh.1 };
        path.targetInfo.scanLineOrdering = DISPLAYCONFIG_SCANLINE_ORDERING(self.scan_order);
        topology.modes.push(DISPLAYCONFIG_MODE_INFO {
            infoType: DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE, id: path.sourceInfo.id, adapterId: path.sourceInfo.adapterId,
            Anonymous: DISPLAYCONFIG_MODE_INFO_0 { sourceMode: DISPLAYCONFIG_SOURCE_MODE {
                width: self.width, height: self.height, pixelFormat: DISPLAYCONFIG_PIXELFORMAT(self.format),
                position: POINTL { x: self.x, y: self.y },
            } },
        });
        topology.paths.push(path);
        extended_mode(&topology, &path)?;
        topology.apply(persist)
    }
}

fn dedicated_output(topology: &Topology) -> Result<Option<(usize, String)>> {
    let mut active = topology.paths.iter().enumerate()
        .filter_map(|(index, path)| target_identity(path).map(|identity| (index, identity)));
    let observed = active.next();
    ensure!(active.next().is_none(), "Há mais de um monitor MttVDD ativo. Deixe somente a saída dedicada ao Nexus.");
    Ok(observed)
}

fn save(path: &Path, output: &SavedOutput) -> Result<()> {
    let temporary = path.with_extension("tmp");
    let mut file = File::create(&temporary)?;
    file.write_all(&serde_json::to_vec(output)?)?;
    file.sync_all()?;
    drop(file);
    fs::rename(temporary, path)?;
    Ok(())
}

pub struct Lease {
    _lock: File,
    path: PathBuf,
    owner: String,
}

impl Lease {
    fn open(store: &Path, owner: &str) -> Result<Self> {
        ensure!(owner.len() == 32 && owner.bytes().all(|byte| byte.is_ascii_hexdigit()), "Sessão VDD inválida.");
        let base = store.parent().context("Pasta de sessão VDD indisponível.")?;
        let lock = OpenOptions::new().read(true).write(true).create(true).truncate(false)
            .open(base.join("vdd-session.lock"))?;
        fs2::FileExt::try_lock_exclusive(&lock).context("Outra sessão é proprietária do monitor virtual.")?;
        Ok(Self { _lock: lock, path: base.join("vdd-session.json"), owner: owner.to_owned() })
    }

    fn read(&self) -> Result<Option<SavedOutput>> {
        match fs::read(&self.path) {
            Ok(data) => Ok(Some(serde_json::from_slice(&data)?)),
            Err(error) if error.kind() == ErrorKind::NotFound => Ok(None),
            Err(error) => Err(error.into()),
        }
    }

    pub fn claim(store: &Path, owner: &str) -> Result<Self> {
        let lease = Self::open(store, owner)?;
        let topology = Topology::query(QDC_ONLY_ACTIVE_PATHS)?;
        let observed = dedicated_output(&topology)?;
        let previous = lease.read()?;
        let needs_attach = observed.is_none();
        let mut output = if let Some((index, identity)) = observed {
            let path = &topology.paths[index];
            let mode = extended_mode(&topology, path)?;
            match previous {
                Some(saved) if saved.owner.is_some() || saved.keep_detached => {
                    ensure!(saved.identity == identity, "A saída anterior mudou. Confira a topologia no Windows.");
                    saved
                }
                _ => SavedOutput::capture(identity, path, mode),
            }
        } else {
            previous.context("Estenda a tela para um único monitor MttVDD no Windows antes do primeiro uso.")?
        };
        output.owner = Some(owner.to_owned());
        save(&lease.path, &output)?;
        if needs_attach {
            output.attach(topology, false).context("Não foi possível reativar o monitor virtual")?;
        }
        let deadline = Instant::now() + Duration::from_secs(3);
        loop {
            let monitors = super::monitors::list()?;
            let mut virtual_monitors = monitors.iter().filter(|monitor| monitor.virtual_display);
            if let Some(monitor) = virtual_monitors.next() {
                ensure!(virtual_monitors.next().is_none()
                    && monitor.device_path.eq_ignore_ascii_case(&output.identity),
                    "A saída enumerada para captura não corresponde ao MttVDD dedicado.");
                break;
            }
            ensure!(Instant::now() < deadline, "A saída MttVDD não apareceu para captura.");
            std::thread::sleep(Duration::from_millis(100));
        }
        println!("nexus-vdd claimed");
        Ok(lease)
    }

    pub fn release(&self) -> Result<()> {
        let Some(mut output) = self.read()? else { return Ok(()); };
        if output.owner.as_deref() != Some(&self.owner) {
            return Ok(());
        }
        let mut topology = Topology::query(QDC_ONLY_ACTIVE_PATHS)?;
        if let Some(index) = topology.paths.iter().position(|path| target_identity(path).as_deref() == Some(&output.identity)) {
            extended_mode(&topology, &topology.paths[index])?;
            topology.paths.remove(index);
            topology.apply(false).context("Não foi possível desconectar o monitor virtual")?;
        }
        output.owner = None;
        save(&self.path, &output)?;
        println!("nexus-vdd released");
        Ok(())
    }

    pub fn recover(store: &Path, owner: &str) -> Result<()> {
        Self::open(store, owner)?.release()
    }

    pub fn configure_idle(store: &Path, save_detached: bool) -> Result<()> {
        // The exclusive lock prevents changing the saved topology while a media worker owns it.
        let lease = Self::open(store, "00000000000000000000000000000000")?;
        let previous = lease.read()?;
        ensure!(!previous.as_ref().is_some_and(|output| output.owner.is_some()),
            "Ainda existe uma sessão MttVDD pendente. Encerre a sessão antes de salvar a configuração.");
        let mut topology = Topology::query(QDC_ONLY_ACTIVE_PATHS)?;
        let active = dedicated_output(&topology)?;
        let mut output = match (save_detached, &active, previous) {
            (true, Some((index, identity)), previous) => {
                ensure!(previous.as_ref().is_none_or(|output| !output.keep_detached || &output.identity == identity),
                    "O monitor virtual ativo é diferente da saída dedicada registrada.");
                let path = &topology.paths[*index];
                let mode = extended_mode(&topology, path)?;
                let mut output = SavedOutput::capture(identity.clone(), path, mode);
                output.keep_detached = previous.is_some_and(|previous| previous.keep_detached);
                output
            }
            (_, _, Some(output)) => output,
            _ => bail!("Estenda a tela para um único MttVDD no Windows antes de configurar a saída dedicada."),
        };

        if let Some((index, identity)) = active {
            ensure!(output.identity == identity, "A saída ativa é diferente do MttVDD registrado.");
            extended_mode(&topology, &topology.paths[index])?;
            // Keep the exact mode and identity recoverable before applying any change.
            save(&lease.path, &output)?;
            if save_detached {
                topology.paths.remove(index);
            }
            topology.apply(true)?;
        } else if save_detached {
            ensure!(has_physical_primary(&topology), "Mantenha um monitor físico como monitor principal.");
            let saved = Topology::query(QDC_DATABASE_CURRENT)?;
            if let Some((index, identity)) = dedicated_output(&saved)? {
                ensure!(output.identity == identity, "A saída gravada é diferente do MttVDD registrado.");
                extended_mode(&saved, &saved.paths[index])?;
                topology.apply(true)?;
            }
        } else {
            output.attach(topology, true)?;
        }

        let saved = Topology::query(QDC_DATABASE_CURRENT)?;
        ensure!(saved.paths.iter().any(|path| target_identity(path).as_deref() == Some(&output.identity)) != save_detached,
            "O Windows não confirmou a configuração persistente do MttVDD.");
        output.keep_detached = save_detached;
        save(&lease.path, &output)?;
        Ok(())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn display(id: u32, x: i32, technology: DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY)
        -> (DISPLAYCONFIG_PATH_INFO, DISPLAYCONFIG_MODE_INFO)
    {
        let mut path = DISPLAYCONFIG_PATH_INFO { flags: ACTIVE, ..Default::default() };
        path.sourceInfo.id = id;
        path.sourceInfo.Anonymous.modeInfoIdx = id;
        path.targetInfo.outputTechnology = technology;
        let mode = DISPLAYCONFIG_MODE_INFO {
            infoType: DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE,
            Anonymous: DISPLAYCONFIG_MODE_INFO_0 { sourceMode: DISPLAYCONFIG_SOURCE_MODE {
                position: POINTL { x, y: 0 }, ..Default::default()
            } },
            ..Default::default()
        };
        (path, mode)
    }

    #[test]
    fn rejects_primary_shared_and_last_display() {
        let (physical, primary) = display(0, 0, DISPLAYCONFIG_OUTPUT_TECHNOLOGY_HDMI);
        let (virtual_display, extended) = display(1, 1920, DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_VIRTUAL);
        let mut topology = Topology { paths: vec![physical, virtual_display], modes: vec![primary, extended] };
        assert!(extended_mode(&topology, &virtual_display).is_ok());
        assert!(extended_mode(&topology, &physical).is_err());
        topology.paths.push(virtual_display);
        assert!(extended_mode(&topology, &virtual_display).is_err());
        topology.paths = vec![virtual_display];
        assert!(extended_mode(&topology, &virtual_display).is_err());
    }

    #[test]
    fn recovery_does_not_claim_another_sessions_output() -> Result<()> {
        let directory = std::env::temp_dir().join(format!("nexus-vdd-owner-test-{}", std::process::id()));
        fs::create_dir(&directory)?;
        let store = directory.join("host.json");
        let owner = "0123456789abcdef0123456789abcdef";
        let other = "11111111111111111111111111111111";
        let mut output = SavedOutput::capture("test".into(), &DISPLAYCONFIG_PATH_INFO::default(),
            DISPLAYCONFIG_SOURCE_MODE::default());
        output.owner = Some(other.into());
        save(&directory.join("vdd-session.json"), &output)?;
        Lease::recover(&store, owner)?;
        {
            let lease = Lease::open(&store, owner)?;
            assert_eq!(lease.read()?.unwrap().owner.as_deref(), Some(other));
            assert!(Lease::open(&store, other).is_err());
        }
        fs::remove_file(directory.join("vdd-session.json"))?;
        fs::remove_file(directory.join("vdd-session.lock"))?;
        fs::remove_dir(&directory)?;
        Ok(())
    }

    #[test]
    #[ignore = "muda temporariamente a saída MttVDD dedicada no desktop interativo"]
    fn detaches_and_reattaches_the_dedicated_output() -> Result<()> {
        let initial = Topology::query(QDC_ONLY_ACTIVE_PATHS)?;
        let mut mtt = initial.paths.iter().filter_map(|path| target_identity(path).map(|identity| (path, identity)));
        let (path, identity) = mtt.next().context("Nenhum MttVDD ativo para o ensaio.")?;
        ensure!(mtt.next().is_none(), "Mais de uma saída MttVDD ativa.");
        let original = SavedOutput::capture(identity, path, extended_mode(&initial, path)?);
        let directory = std::env::temp_dir().join(format!("nexus-vdd-hardware-test-{}", std::process::id()));
        fs::create_dir(&directory)?;
        let store = directory.join("host.json");
        let owner = "0123456789abcdef0123456789abcdef";
        let active = || -> Result<Option<DISPLAYCONFIG_SOURCE_MODE>> {
            let topology = Topology::query(QDC_ONLY_ACTIVE_PATHS)?;
            topology.paths.iter().find(|path| target_identity(path).as_deref() == Some(&original.identity))
                .map(|path| topology.source_mode(path)).transpose()
        };
        let result = (|| -> Result<()> {
            let lease = Lease::claim(&store, owner)?;
            drop(lease); // Simula a saída do processo antes da limpeza cooperativa.
            Lease::recover(&store, owner)?;
            ensure!(active()?.is_none(), "A saída virtual continua ligada ao desktop.");
            let lease = Lease::claim(&store, owner)?;
            let mode = active()?.context("A saída virtual não voltou na sessão seguinte.")?;
            ensure!((mode.width, mode.height, mode.position.x, mode.position.y) ==
                (original.width, original.height, original.x, original.y), "A geometria da saída virtual mudou.");
            lease.release()?;
            ensure!(active()?.is_none(), "A parada cooperativa não retirou a saída virtual.");
            Ok(())
        })();
        if active()?.is_none() {
            initial.apply(false).context("Não foi possível restaurar a topologia inicial do ensaio")?;
        }
        fs::remove_file(directory.join("vdd-session.json"))?;
        fs::remove_file(directory.join("vdd-session.lock"))?;
        fs::remove_dir(&directory)?;
        result
    }
}

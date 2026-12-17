#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

use serde::{Deserialize, Serialize};
use std::{
    collections::HashMap,
    fs::{self, File},
    io::{self, Cursor},
    path::{Path, PathBuf},
    process::{Child, Command, Stdio},
    sync::Mutex,
};
use tauri::{Manager, State};

include!(concat!(env!("OUT_DIR"), "/embedded_bot.rs"));

const MAX_PROFILE_LENGTH: usize = 48;
const MAX_ACCOUNT_FIELD_LENGTH: usize = 64;
const MAX_BUNDLE_UNPACKED_BYTES: u64 = 2 * 1024 * 1024 * 1024;

#[derive(Clone, Debug, Deserialize, Serialize)]
#[serde(rename_all = "camelCase")]
struct Account {
    id: String,
    label: String,
    profile: String,
    login_name: String,
    character: String,
    server: String,
    mode: String,
}

#[derive(Debug, Deserialize)]
#[serde(rename_all = "camelCase")]
struct AccountInput {
    id: Option<String>,
    label: String,
    profile: String,
    login_name: String,
    character: String,
    server: String,
    mode: String,
}

#[derive(Clone, Debug, Default, Deserialize, Serialize)]
#[serde(rename_all = "camelCase", default)]
struct AppSettings {
    accounts: Vec<Account>,
    engine_path: Option<String>,
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct DashboardState {
    accounts: Vec<Account>,
    running_ids: Vec<String>,
    engine_ready: bool,
    engine_label: String,
    engine_path: Option<String>,
}

struct RunningProcess {
    child: Child,
    profile: String,
}

fn ensure_runtime_directories(runtime_dir: &Path) -> Result<(), String> {
    for relative in ["User", "User/Logs", "Data/Logs"] {
        fs::create_dir_all(runtime_dir.join(relative))
            .map_err(|error| format!("Could not prepare OasisBot data folders: {error}"))?;
    }
    Ok(())
}

struct AppState {
    app_data_dir: PathBuf,
    settings_path: PathBuf,
    settings: Mutex<AppSettings>,
    persistence: Mutex<()>,
    processes: Mutex<HashMap<String, RunningProcess>>,
}

impl AppState {
    fn new(app_data_dir: PathBuf) -> Result<Self, String> {
        fs::create_dir_all(&app_data_dir)
            .map_err(|error| format!("Could not create the application data directory: {error}"))?;

        let settings_path = app_data_dir.join("accounts.json");
        let settings = if settings_path.is_file() {
            let contents = fs::read_to_string(&settings_path)
                .map_err(|error| format!("Could not read account settings: {error}"))?;
            serde_json::from_str(&contents)
                .map_err(|error| format!("The account settings file is invalid: {error}"))?
        } else {
            AppSettings::default()
        };

        Ok(Self {
            app_data_dir,
            settings_path,
            settings: Mutex::new(settings),
            persistence: Mutex::new(()),
            processes: Mutex::new(HashMap::new()),
        })
    }

    fn settings_snapshot(&self) -> Result<AppSettings, String> {
        self.settings
            .lock()
            .map(|settings| settings.clone())
            .map_err(|_| "Could not access application settings.".to_string())
    }

    fn persist_settings(&self) -> Result<(), String> {
        let _guard = self
            .persistence
            .lock()
            .map_err(|_| "Could not save application settings.".to_string())?;
        let settings = self.settings_snapshot()?;
        let serialized = serde_json::to_vec_pretty(&settings)
            .map_err(|error| format!("Could not serialize account settings: {error}"))?;
        let temporary_path = self.settings_path.with_extension("json.tmp");
        fs::write(&temporary_path, serialized)
            .map_err(|error| format!("Could not save account settings: {error}"))?;

        if self.settings_path.exists() {
            fs::remove_file(&self.settings_path)
                .map_err(|error| format!("Could not update the account settings file: {error}"))?;
        }
        fs::rename(&temporary_path, &self.settings_path)
            .map_err(|error| format!("Could not replace the account settings file: {error}"))
    }

    fn refresh_processes(&self) -> Result<Vec<String>, String> {
        let mut processes = self
            .processes
            .lock()
            .map_err(|_| "Could not access running sessions.".to_string())?;

        let mut finished = Vec::new();
        for (account_id, running) in processes.iter_mut() {
            match running.child.try_wait() {
                Ok(Some(_)) => finished.push(account_id.clone()),
                Ok(None) | Err(_) => {}
            }
        }

        for account_id in finished {
            processes.remove(&account_id);
        }

        Ok(processes.keys().cloned().collect())
    }

    fn resolve_engine(&self) -> Result<(PathBuf, bool), String> {
        let settings = self.settings_snapshot()?;
        if let Some(path) = settings.engine_path {
            let executable = PathBuf::from(path);
            if executable.is_file() {
                return Ok((executable, false));
            }
            return Err("The saved OasisBot.exe path no longer exists. Update it in Settings.".to_string());
        }

        let executable = self.ensure_embedded_engine()?;
        Ok((executable, true))
    }

    fn ensure_embedded_engine(&self) -> Result<PathBuf, String> {
        if EMBEDDED_BOT_ZIP.is_empty() {
            return Err("This build does not include OasisBot. Select an OasisBot.exe path in Settings.".to_string());
        }

        let runtime_root = self.app_data_dir.join("runtime");
        let runtime_dir = runtime_root.join(format!(
            "oasisbot-{}-{}",
            safe_version(EMBEDDED_BOT_VERSION),
            EMBEDDED_BOT_FINGERPRINT
        ));
        let executable = runtime_dir.join("OasisBot.exe");
        if executable.is_file() {
            ensure_runtime_directories(&runtime_dir)?;
            return Ok(executable);
        }

        fs::create_dir_all(&runtime_root)
            .map_err(|error| format!("Could not prepare the OasisBot engine folder: {error}"))?;
        let stage_dir = runtime_root.join(format!(
            ".extract-{}-{}-{}",
            std::process::id(),
            safe_version(EMBEDDED_BOT_VERSION),
            EMBEDDED_BOT_FINGERPRINT
        ));
        if stage_dir.exists() {
            fs::remove_dir_all(&stage_dir)
                .map_err(|error| format!("Could not clean up a previous extraction: {error}"))?;
        }

        let extraction_result = (|| -> Result<(), String> {
            fs::create_dir_all(&stage_dir)
                .map_err(|error| format!("Could not create the OasisBot extraction folder: {error}"))?;

            let mut archive = zip::ZipArchive::new(Cursor::new(EMBEDDED_BOT_ZIP))
                .map_err(|error| format!("The embedded OasisBot engine archive is invalid: {error}"))?;
            let mut total_unpacked = 0_u64;

            for index in 0..archive.len() {
                let mut entry = archive
                    .by_index(index)
                    .map_err(|error| format!("Could not read a file from the OasisBot engine: {error}"))?;
                total_unpacked = total_unpacked.saturating_add(entry.size());
                if total_unpacked > MAX_BUNDLE_UNPACKED_BYTES {
                    return Err("The extracted OasisBot engine exceeds the allowed size.".to_string());
                }

                let relative_path = entry
                    .enclosed_name()
                    .ok_or_else(|| "The OasisBot engine contains an unsafe file path.".to_string())?
                    .to_owned();
                let output_path = stage_dir.join(relative_path);

                if entry.is_dir() {
                    fs::create_dir_all(&output_path)
                        .map_err(|error| format!("Could not create an OasisBot engine folder: {error}"))?;
                    continue;
                }

                if let Some(parent) = output_path.parent() {
                    fs::create_dir_all(parent)
                        .map_err(|error| format!("Could not create an OasisBot engine folder: {error}"))?;
                }
                let mut output = File::create(&output_path)
                    .map_err(|error| format!("Could not prepare an OasisBot engine file: {error}"))?;
                io::copy(&mut entry, &mut output)
                    .map_err(|error| format!("Could not extract the OasisBot engine files: {error}"))?;
            }

            if !stage_dir.join("OasisBot.exe").is_file() {
                return Err("The embedded archive does not contain OasisBot.exe at its root.".to_string());
            }

            if runtime_dir.exists() {
                fs::remove_dir_all(&runtime_dir)
                    .map_err(|error| format!("Could not replace the previous OasisBot engine: {error}"))?;
            }
            fs::rename(&stage_dir, &runtime_dir)
                .map_err(|error| format!("Could not install the extracted OasisBot engine: {error}"))?;
            Ok(())
        })();

        if extraction_result.is_err() && stage_dir.exists() {
            let _ = fs::remove_dir_all(&stage_dir);
        }
        extraction_result?;

        if executable.is_file() {
            ensure_runtime_directories(&runtime_dir)?;
            Ok(executable)
        } else {
            Err("OasisBot.exe was not found after extracting the engine.".to_string())
        }
    }

    fn stop_account(&self, account_id: &str) -> Result<bool, String> {
        let running = self
            .processes
            .lock()
            .map_err(|_| "Could not access running sessions.".to_string())?
            .remove(account_id);

        if let Some(running) = running {
            terminate_process(running.child)?;
            Ok(true)
        } else {
            Ok(false)
        }
    }

    fn stop_all(&self) -> Result<usize, String> {
        let processes = {
            let mut running = self
                .processes
                .lock()
                .map_err(|_| "Could not access running sessions.".to_string())?;
            std::mem::take(&mut *running)
        };

        let count = processes.len();
        let mut errors = Vec::new();
        for (_, running) in processes {
            if let Err(error) = terminate_process(running.child) {
                errors.push(error);
            }
        }

        if errors.is_empty() {
            Ok(count)
        } else {
            Err(errors.join("\n"))
        }
    }
}

fn safe_version(version: &str) -> String {
    let safe = version
        .chars()
        .map(|character| if character.is_ascii_alphanumeric() || character == '.' || character == '-' { character } else { '_' })
        .collect::<String>();
    if safe.is_empty() { "unknown".to_string() } else { safe }
}

fn validate_account(input: AccountInput) -> Result<Account, String> {
    let label = input.label.trim().to_string();
    let profile = input.profile.trim().to_string();
    let login_name = input.login_name.trim().to_string();
    let character = input.character.trim().to_string();
    let server = input.server.trim().to_string();

    if label.is_empty() || label.chars().count() > MAX_ACCOUNT_FIELD_LENGTH {
        return Err("A display name is required (maximum 64 characters).".to_string());
    }
    if profile.is_empty() || profile.chars().count() > MAX_PROFILE_LENGTH {
        return Err("A profile name is required (maximum 48 characters).".to_string());
    }
    if !profile
        .chars()
        .all(|character| character.is_ascii_alphanumeric() || matches!(character, ' ' | '_' | '-'))
    {
        return Err("Profile names may contain only English letters, numbers, spaces, hyphens, and underscores.".to_string());
    }
    if ["profiles", "settings"].iter().any(|reserved| profile.eq_ignore_ascii_case(reserved)) {
        return Err("This name is reserved by OasisBot. Choose another profile name.".to_string());
    }
    if login_name.chars().count() > MAX_ACCOUNT_FIELD_LENGTH
        || character.chars().count() > MAX_ACCOUNT_FIELD_LENGTH
        || server.chars().count() > MAX_ACCOUNT_FIELD_LENGTH
    {
        return Err("One of the fields exceeds the 64-character limit.".to_string());
    }
    if input.mode != "client" && input.mode != "clientless" {
        return Err("The launch mode is invalid.".to_string());
    }

    Ok(Account {
        id: input.id.unwrap_or_default(),
        label,
        profile,
        login_name,
        character,
        server,
        mode: input.mode,
    })
}

fn persist_after_update(state: &AppState) -> Result<(), String> {
    state.persist_settings()
}

#[tauri::command]
async fn get_dashboard_state(state: State<'_, AppState>) -> Result<DashboardState, String> {
    let running_ids = state.refresh_processes()?;
    let settings = state.settings_snapshot()?;
    let custom_engine_path = settings.engine_path.clone();

    let (engine_ready, engine_label) = match state.resolve_engine() {
        Ok((_, bundled)) if bundled => (
            true,
            format!("OasisBot {} · Bundled", EMBEDDED_BOT_VERSION),
        ),
        Ok(_) => (true, "OasisBot · Local path".to_string()),
        Err(error) => (false, error),
    };

    Ok(DashboardState {
        accounts: settings.accounts,
        running_ids,
        engine_ready,
        engine_label,
        engine_path: custom_engine_path,
    })
}

#[tauri::command(rename_all = "camelCase")]
fn save_account(input: AccountInput, state: State<'_, AppState>) -> Result<Account, String> {
    let mut account = validate_account(input)?;
    if !account.id.is_empty()
        && state
            .processes
            .lock()
            .map_err(|_| "Could not access running sessions.".to_string())?
            .contains_key(&account.id)
    {
        return Err("Stop the session before editing the account.".to_string());
    }

    let mut settings = state
        .settings
        .lock()
        .map_err(|_| "Could not access application settings.".to_string())?;

    if settings.accounts.iter().any(|existing| {
        existing.profile.eq_ignore_ascii_case(&account.profile) && existing.id != account.id
    }) {
        return Err("That profile name is already in use. Each account must have a unique profile.".to_string());
    }

    if account.id.is_empty() {
        account.id = uuid::Uuid::new_v4().to_string();
        settings.accounts.push(account.clone());
    } else if let Some(existing) = settings.accounts.iter_mut().find(|existing| existing.id == account.id) {
        *existing = account.clone();
    } else {
        return Err("The account to edit no longer exists.".to_string());
    }
    drop(settings);

    persist_after_update(&state)?;
    Ok(account)
}

#[tauri::command(rename_all = "camelCase")]
fn delete_account(account_id: String, state: State<'_, AppState>) -> Result<(), String> {
    {
        let processes = state
            .processes
            .lock()
            .map_err(|_| "Could not access running sessions.".to_string())?;
        if processes.contains_key(&account_id) {
            return Err("Stop the session before deleting the account.".to_string());
        }
    }

    let mut settings = state
        .settings
        .lock()
        .map_err(|_| "Could not access application settings.".to_string())?;
    let original_length = settings.accounts.len();
    settings.accounts.retain(|account| account.id != account_id);
    if settings.accounts.len() == original_length {
        return Err("The account to delete was not found.".to_string());
    }
    drop(settings);

    persist_after_update(&state)
}

#[tauri::command(rename_all = "camelCase")]
async fn start_account(account_id: String, state: State<'_, AppState>) -> Result<(), String> {
    let _ = state.refresh_processes()?;
    let account = state
        .settings_snapshot()?
        .accounts
        .into_iter()
        .find(|account| account.id == account_id)
        .ok_or_else(|| "The account to start was not found.".to_string())?;

    let mut processes = state
        .processes
        .lock()
        .map_err(|_| "Could not access running sessions.".to_string())?;
    if processes.contains_key(&account_id) {
        return Err("This account is already running.".to_string());
    }
    if processes.values().any(|process| process.profile.eq_ignore_ascii_case(&account.profile)) {
        return Err("This profile is already running in another session.".to_string());
    }

    let (executable, _) = state.resolve_engine()?;
    let working_dir = executable
        .parent()
        .ok_or_else(|| "The OasisBot.exe path is invalid.".to_string())?;
    let mut command = Command::new(&executable);
    command.current_dir(working_dir);
    command.arg("--profile").arg(&account.profile);
    if !account.login_name.is_empty() {
        command.arg("--account").arg(&account.login_name);
    }
    if !account.character.is_empty() {
        command.arg("--character").arg(&account.character);
    }
    if account.mode == "clientless" {
        command.arg("--launch-clientless");
    } else {
        command.arg("--launch-client");
    }
    command.stdin(Stdio::null()).stdout(Stdio::null()).stderr(Stdio::null());

    #[cfg(target_os = "windows")]
    {
        use std::os::windows::process::CommandExt;
        command.creation_flags(0x08000000);
    }

    let child = command.spawn().map_err(|error| {
        format!("Could not start OasisBot.exe. Check the engine version and path: {error}")
    })?;
    processes.insert(
        account_id,
        RunningProcess {
            child,
            profile: account.profile,
        },
    );
    Ok(())
}

#[tauri::command(rename_all = "camelCase")]
fn stop_account(account_id: String, state: State<'_, AppState>) -> Result<(), String> {
    state.stop_account(&account_id)?;
    Ok(())
}

#[tauri::command]
fn stop_all(state: State<'_, AppState>) -> Result<usize, String> {
    state.stop_all()
}

#[tauri::command]
fn set_engine_path(path: Option<String>, state: State<'_, AppState>) -> Result<(), String> {
    let normalized_path = match path {
        Some(path) if !path.trim().is_empty() => {
            let supplied = PathBuf::from(path.trim());
            if !supplied.is_file() {
                return Err("The file was not found at the specified path.".to_string());
            }
            let file_name = supplied
                .file_name()
                .and_then(|name| name.to_str())
                .unwrap_or_default();
            if !file_name.eq_ignore_ascii_case("OasisBot.exe") {
                return Err("Select the OasisBot.exe file.".to_string());
            }
            let canonical = supplied
                .canonicalize()
                .map_err(|error| format!("Could not validate the file path: {error}"))?;
            Some(canonical.to_string_lossy().into_owned())
        }
        _ => None,
    };

    {
        let mut settings = state
            .settings
            .lock()
            .map_err(|_| "Could not access application settings.".to_string())?;
        settings.engine_path = normalized_path;
    }
    persist_after_update(&state)
}

fn terminate_process(mut child: Child) -> Result<(), String> {
    if matches!(child.try_wait(), Ok(Some(_))) {
        return Ok(());
    }

    #[cfg(target_os = "windows")]
    {
        use std::os::windows::process::CommandExt;
        let pid = child.id().to_string();
        let mut taskkill = Command::new("taskkill");
        taskkill
            .args(["/PID", pid.as_str(), "/T", "/F"])
            .stdin(Stdio::null())
            .stdout(Stdio::null())
            .stderr(Stdio::null())
            .creation_flags(0x08000000);
        let _ = taskkill.status();
    }

    match child.try_wait() {
        Ok(Some(_)) => Ok(()),
        _ => {
            let _ = child.kill();
            child
                .wait()
                .map(|_| ())
                .map_err(|error| format!("Could not stop the OasisBot session: {error}"))
        }
    }
}

fn main() {
    let app = tauri::Builder::default()
        .setup(|app| {
            let app_data_dir = app.path().app_local_data_dir()?;
            let state = AppState::new(app_data_dir).map_err(std::io::Error::other)?;
            app.manage(state);
            Ok(())
        })
        .invoke_handler(tauri::generate_handler![
            get_dashboard_state,
            save_account,
            delete_account,
            start_account,
            stop_account,
            stop_all,
            set_engine_path
        ])
        .build(tauri::generate_context!())
        .expect("Could not start Oasis Control");

    app.run(|app_handle, event| {
        if matches!(event, tauri::RunEvent::Exit) {
            if let Some(state) = app_handle.try_state::<AppState>() {
                let _ = state.stop_all();
            }
        }
    });
}

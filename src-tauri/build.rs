use std::{
    collections::hash_map::DefaultHasher,
    env, fs,
    hash::{Hash, Hasher},
    path::PathBuf,
};

fn main() {
    let out_dir = PathBuf::from(env::var_os("OUT_DIR").expect("Cargo did not set OUT_DIR"));
    let archive_path = out_dir.join("oasisbot_bundle.zip");
    let generated_path = out_dir.join("embedded_bot.rs");

    println!("cargo:rerun-if-env-changed=OASISBOT_BUNDLE");
    println!("cargo:rerun-if-env-changed=OASISBOT_VERSION");

    let bundle = env::var_os("OASISBOT_BUNDLE").map(PathBuf::from);
    let version = env::var("OASISBOT_VERSION").unwrap_or_else(|_| "not bundled".to_string());

    match bundle {
        Some(path) if path.is_file() => {
            println!("cargo:rerun-if-changed={}", path.display());
            fs::copy(&path, &archive_path).expect("Failed to copy the OasisBot bundle into the build output");
            println!("cargo:warning=Embedding OasisBot engine bundle from {}", path.display());
        }
        Some(path) => {
            panic!("OASISBOT_BUNDLE does not point to a file: {}", path.display());
        }
        None => {
            fs::write(&archive_path, b"").expect("Failed to create an empty OasisBot bundle placeholder");
            println!("cargo:warning=No OasisBot bundle supplied; set OASISBOT_BUNDLE to build a self-contained executable");
        }
    }

    let bundle_bytes = fs::read(&archive_path).expect("Failed to read the embedded OasisBot bundle");
    let mut hasher = DefaultHasher::new();
    bundle_bytes.hash(&mut hasher);
    let fingerprint = format!("{:016x}", hasher.finish());

    let generated = format!(
        "pub static EMBEDDED_BOT_ZIP: &[u8] = include_bytes!({:?});\npub const EMBEDDED_BOT_VERSION: &str = {:?};\npub const EMBEDDED_BOT_FINGERPRINT: &str = {:?};\n",
        archive_path.to_string_lossy(),
        version,
        fingerprint
    );
    fs::write(generated_path, generated).expect("Failed to generate embedded OasisBot constants");

    tauri_build::build();
}

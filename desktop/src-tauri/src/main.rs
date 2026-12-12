#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

use serde_json::Value;
use std::{io::{BufRead, BufReader, Write}, os::windows::process::CommandExt,
    process::{Child, ChildStdin, ChildStdout, Command, Stdio}, sync::Mutex};
use tauri::{Manager, PhysicalPosition, PhysicalSize, WindowEvent, WebviewWindow,
    tray::{MouseButton, MouseButtonState, TrayIconBuilder, TrayIconEvent}};

struct SidebarMica(bool);

#[repr(C)]
struct Margins {
    left: i32,
    right: i32,
    top: i32,
    bottom: i32,
}

#[link(name = "dwmapi")]
extern "system" {
    fn DwmExtendFrameIntoClientArea(hwnd: *mut std::ffi::c_void, margins: *const Margins) -> i32;
}

fn apply_sidebar_mica(window: &WebviewWindow) -> bool {
    let Ok(hwnd) = window.hwnd() else { return false; };
    if window_vibrancy::apply_mica(window, Some(true)).is_err() { return false; }
    let margins = Margins { left: -1, right: -1, top: -1, bottom: -1 };
    unsafe { DwmExtendFrameIntoClientArea(hwnd.0, &margins) >= 0 }
}

#[tauri::command]
fn sidebar_mica(mica: tauri::State<'_, SidebarMica>) -> bool { mica.0 }

struct Engine {
    child: Child,
    input: ChildStdin,
    output: BufReader<ChildStdout>,
}

impl Engine {
    fn start() -> std::io::Result<Self> {
        let desktop = std::env::current_exe()?;
        let path = desktop.with_file_name("CodingPresence.Engine.exe");
        let mut child = Command::new(path).arg("--engine").env("CODING_PRESENCE_DESKTOP", desktop).creation_flags(0x08000000)
            .stdin(Stdio::piped()).stdout(Stdio::piped()).stderr(Stdio::null()).spawn()?;
        let input = child.stdin.take().unwrap();
        let output = BufReader::new(child.stdout.take().unwrap());
        Ok(Self { child, input, output })
    }

    fn send(&mut self, request: Value) -> Result<Value, String> {
        writeln!(self.input, "{request}").map_err(|e| e.to_string())?;
        let mut reply = String::new();
        self.output.read_line(&mut reply).map_err(|e| e.to_string())?;
        if reply.is_empty() { return Err("The activity engine exited. Close the legacy tray and restart Coding Presence.".into()); }
        let value: Value = serde_json::from_str(&reply).map_err(|e| e.to_string())?;
        match value.get("error").and_then(Value::as_str) {
            Some(error) => Err(error.into()),
            None => Ok(value.get("data").cloned().unwrap_or(Value::Null)),
        }
    }
}

impl Drop for Engine {
    fn drop(&mut self) {
        let _ = writeln!(self.input, "{{\"action\":\"quit\"}}");
        for _ in 0..15 {
            if self.child.try_wait().ok().flatten().is_some() { return; }
            std::thread::sleep(std::time::Duration::from_millis(100));
        }
        let _ = self.child.kill();
        let _ = self.child.wait();
    }
}

#[tauri::command]
async fn engine(app: tauri::AppHandle, request: Value) -> Result<Value, String> {
    if request["action"] == "quit" { return Err("Use the desktop exit command.".into()); }
    tauri::async_runtime::spawn_blocking(move || {
        app.state::<Mutex<Engine>>().lock().map_err(|e| e.to_string())?.send(request)
    }).await.map_err(|e| e.to_string())?
}

fn show_main(app: &tauri::AppHandle) {
    if let Some(window) = app.get_webview_window("main") {
        let _ = window.show();
        let _ = window.unminimize();
        let _ = window.set_focus();
    }
}

#[tauri::command]
fn open_page(app: tauri::AppHandle, page: String) {
    use tauri::Emitter;
    if let Some(tray) = app.get_webview_window("tray") { let _ = tray.hide(); }
    show_main(&app);
    let _ = app.emit_to("main", "navigate", page);
}

#[tauri::command]
fn exit_app(app: tauri::AppHandle) { app.exit(0); }

fn popup(window: &WebviewWindow, at: PhysicalPosition<f64>) {
    if window.is_visible().unwrap_or(false) { let _ = window.hide(); return; }
    if let Ok(Some(monitor)) = window.monitor_from_point(at.x, at.y) {
        let area = monitor.work_area();
        let scale = monitor.scale_factor();
        let width = ((300.0 * scale) as u32).min(area.size.width);
        let height = ((470.0 * scale) as u32).min(area.size.height);
        let left = area.position.x;
        let top = area.position.y;
        let right = left + area.size.width as i32;
        let bottom = top + area.size.height as i32;
        let x = (at.x as i32 - width as i32 / 2).clamp(left, right - width as i32);
        let y = if at.y as i32 >= bottom { bottom - height as i32 }
            else if (at.y as i32) < top { top }
            else { (at.y as i32 - height as i32).clamp(top, bottom - height as i32) };
        let _ = window.set_size(PhysicalSize::new(width, height));
        let _ = window.set_position(PhysicalPosition::new(x, y));
    }
    let _ = window.show();
    let _ = window.set_focus();
}

fn main() {
    tauri::Builder::default()
        .plugin(tauri_plugin_single_instance::init(|app, _, _| show_main(app)))
        .invoke_handler(tauri::generate_handler![engine, open_page, exit_app, sidebar_mica])
        .on_window_event(|window, event| match event {
            WindowEvent::CloseRequested { api, .. } => { api.prevent_close(); let _ = window.hide(); }
            WindowEvent::Focused(false) if window.label() == "tray" => { let _ = window.hide(); }
            _ => {}
        })
        .setup(|app| {
            app.manage(Mutex::new(Engine::start()?));
            let mica = app.get_webview_window("main").as_ref().is_some_and(apply_sidebar_mica);
            app.manage(SidebarMica(mica));
            TrayIconBuilder::with_id("presence").tooltip("Coding Presence")
                .icon(app.default_window_icon().unwrap().clone())
                .on_tray_icon_event(|tray, event| {
                    let app = tray.app_handle();
                    if let TrayIconEvent::Click { button, button_state: MouseButtonState::Up, position, .. } = event {
                        match button {
                            MouseButton::Left => show_main(app),
                            MouseButton::Right => if let Some(window) = app.get_webview_window("tray") { popup(&window, position); },
                            _ => {}
                        }
                    }
                }).build(app)?;
            if !std::env::args().any(|arg| arg == "--background") { show_main(app.handle()); }
            Ok(())
        })
        .build(tauri::generate_context!())
        .expect("Coding Presence setup failed")
        .run(|app, event| {
            if let tauri::RunEvent::Exit = event {
                if let Some(state) = app.try_state::<Mutex<Engine>>() {
                    if let Ok(mut engine) = state.lock() {
                        let _ = engine.send(serde_json::json!({"action":"quit"}));
                    }
                }
            }
        });
}

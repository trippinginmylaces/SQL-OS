// Ajustes extras, um interruptor para cada. O que esta ligado e lido do proprio Windows, nao de uma anotacao.
// Antes de mudar, guarda como estava em extras-antes.txt; desligar volta para isso (ou para o padrao do Windows).
use crate::{comum::*, motor, win};
use std::{fs, path::Path};
use windows::Win32::System::Services::*;

const LISTA: &str = include_str!("../../turbo/extras.txt");
const HIBER: (&str, &str) = (r"HKLM\SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled");

#[derive(Clone, Copy)] enum Item<'a> { Reg { chave: &'a str, nome: &'a str, forma: &'a str, novo: &'a str, padrao: &'a str }, Serv { nome: &'a str, novo: &'a str, padrao: &'a str }, Jeito(&'a str), Hiber }
struct Extra<'a> { c: Vec<&'a str>, itens: Vec<Item<'a>> }
impl Extra<'_> { fn id(&self) -> &str { self.c[0] } fn admin(&self) -> bool { self.c[7] == "1" } }

fn ler(t: &str) -> Vec<Extra<'_>> {
    let mut v: Vec<Extra> = vec![];
    for l in t.lines().filter(|l| !l.is_empty() && !l.starts_with('#')) {
        if let Some(x) = l.strip_prefix('@') { v.push(Extra { c: x.split('|').collect(), itens: vec![] }); continue; }
        let p: Vec<&str> = l.split('|').collect(); let Some(u) = v.last_mut() else { continue };
        match p[0] { "r" => u.itens.push(Item::Reg { chave: p[1], nome: p[2], forma: p[3], novo: p[4], padrao: p[5] }), "s" => u.itens.push(Item::Serv { nome: p[1], novo: p[2], padrao: p[3] }), "v" => u.itens.push(Item::Jeito(p[1])), "h" => u.itens.push(Item::Hiber), _ => {} }
    }
    v
}

// ---------- ler e gravar um item; o estado e sempre "forma|valor" ----------
fn valor(chave: &str, nome: &str) -> Option<String> { let c = format!("r|{chave}|{nome}|"); motor::antes(chave, nome)?.strip_prefix(&c).map(|x| x.to_string()) }
fn chave_serv(n: &str) -> String { format!(r"HKLM\SYSTEM\CurrentControlSet\Services\{n}") }
fn jeito(n: &str, novo: Option<[i32; 3]>) -> Option<[i32; 3]> {
    unsafe {
        let mut a = novo.unwrap_or_default(); let grava = novo.is_some(); let fl = if grava { 3 } else { 0 };
        if n == "mouse" { return (win::SystemParametersInfoW(if grava { 4 } else { 3 }, 0, a.as_mut_ptr() as win::H, fl) != 0).then_some(a); }
        // teclas de aderencia: so muda o bit do atalho (Shift 5 vezes), o resto fica como a pessoa deixou
        let mut s = [8u32, 0]; if win::SystemParametersInfoW(0x3A, 8, s.as_mut_ptr() as win::H, 0) == 0 { return None; }
        if grava { s[1] = if a[2] != 0 { s[1] | 4 } else { s[1] & !4 }; if win::SystemParametersInfoW(0x3B, 8, s.as_mut_ptr() as win::H, 3) == 0 { return None; } }
        a[2] = (s[1] & 4 != 0) as i32; Some(a)
    }
}
fn agora(i: &Item) -> Option<String> {
    match i {
        Item::Reg { chave, nome, .. } => valor(chave, nome),
        Item::Serv { nome, .. } => valor(&chave_serv(nome), "Start").filter(|x| !x.starts_with('-')),
        Item::Jeito(n) => jeito(n, None).map(|a| format!("v|{},{},{}", a[0], a[1], a[2])),
        Item::Hiber => valor(HIBER.0, HIBER.1).filter(|x| !x.starts_with('-')),
    }
}
fn ligado(i: &Item, a: &str) -> bool {
    match i { Item::Reg { forma, novo, .. } => a == format!("{forma}|{novo}"), Item::Serv { novo, .. } => a == format!("d|{novo}"), Item::Jeito(_) => a.ends_with(",0"), Item::Hiber => a == "d|0" }
}
fn alvo(i: &Item, liga: bool) -> String {
    match (i, liga) {
        (Item::Reg { forma, novo, .. }, true) => format!("{forma}|{novo}"), (Item::Reg { padrao: "-", .. }, _) => "-|".into(), (Item::Reg { forma, padrao, .. }, _) => format!("{forma}|{padrao}"),
        (Item::Serv { novo, .. }, true) => format!("d|{novo}"), (Item::Serv { padrao, .. }, _) => format!("d|{padrao}"),
        (Item::Jeito(_), true) => "v|0,0,0".into(), (Item::Jeito(_), _) => "v|6,10,1".into(), (Item::Hiber, l) => if l { "d|0" } else { "d|1" }.into(),
    }
}
fn por(i: &Item, v: &str) -> Result<(), String> {
    let (f, x) = v.split_once('|').ok_or("valor estranho")?;
    match i {
        Item::Reg { chave, nome, .. } => motor::gravar(chave, nome, f, x),
        Item::Serv { nome, .. } => servico(nome, x.parse().map_err(|_| "valor estranho")?),
        Item::Jeito(n) => { let mut a = [0i32; 3]; for (d, s) in a.iter_mut().zip(x.split(',')) { *d = s.parse().unwrap_or(0); } jeito(n, Some(a)).map(|_| ()).ok_or("o Windows não deixou".into()) }
        Item::Hiber => { use std::os::windows::process::CommandExt; let r = std::process::Command::new(sistema("powercfg.exe")).args(["/hibernate", if x == "0" { "off" } else { "on" }]).creation_flags(0x0800_0000).status(); if matches!(r, Ok(s) if s.success()) { Ok(()) } else { Err("a hibernação não mudou".into()) } }
    }
}
pub fn sistema(n: &str) -> std::path::PathBuf { Path::new(&std::env::var_os("SystemRoot").unwrap_or("C:\\Windows".into())).join("System32").join(n) }
fn servico(n: &str, inicio: u32) -> Result<(), String> {
    if !(2..=4).contains(&inicio) { return Err("valor estranho".into()); }
    unsafe {
        let e = |x: windows::core::Error| format!("serviço {n}: {}", x.message()); let m = OpenSCManagerW(None, None, SC_MANAGER_CONNECT).map_err(e)?;
        let r = (|| { let s = OpenServiceW(m, p(&w(n)), SERVICE_CHANGE_CONFIG | SERVICE_STOP | SERVICE_START).map_err(e)?;
            let r = ChangeServiceConfigW(s, ENUM_SERVICE_TYPE(SERVICE_NO_CHANGE), SERVICE_START_TYPE(inicio), SERVICE_ERROR(SERVICE_NO_CHANGE), None, None, None, None, None, None, None).map_err(e);
            if r.is_ok() { if inicio == 4 { let mut st = SERVICE_STATUS::default(); let _ = ControlService(s, SERVICE_CONTROL_STOP, &mut st); } else if inicio == 2 { let _ = StartServiceW(s, None); } } let _ = CloseServiceHandle(s); r })();
        let _ = CloseServiceHandle(m); r
    }
}

// ---------- o que a tela pede ----------
fn guardado(pasta: &Path) -> Vec<String> { texto(&pasta.join("extras-antes.txt")).lines().map(|l| l.to_string()).collect() }
/// Prefixo da linha guardada: ajuste, tipo e o que ele muda. O valor vem depois.
fn marca(id: &str, i: &Item) -> String { match i { Item::Reg { chave, nome, .. } => format!("{id}|r|{chave}|{nome}|"), Item::Serv { nome, .. } => format!("{id}|s|{nome}|"), Item::Jeito(n) => format!("{id}|v|{n}|"), Item::Hiber => format!("{id}|h|") } }

fn estados(t: &str) -> Vec<(Extra<'_>, bool)> {
    ler(t).into_iter().filter_map(|x| { let v: Vec<bool> = x.itens.iter().filter_map(|i| agora(i).map(|a| ligado(i, &a))).collect(); if v.is_empty() { None } else { let l = v.iter().all(|b| *b); Some((x, l)) } }).collect()
}
pub fn lista(pasta: &Path) -> String {
    let g = guardado(pasta); let v: Vec<String> = estados(LISTA).iter().map(|(x, l)| { let mut sub = x.c[5].to_string(); if x.id() == "hiber" { if let Ok(m) = fs::metadata(r"C:\hiberfil.sys") { sub = sub.replace("Libera espaço", &format!("Libera {:.1} GB", m.len() as f64 / 1073741824.0).replace('.', ",")); } }
        let c: Vec<String> = [x.c[0], x.c[1], x.c[2], x.c[3], x.c[4], &sub].iter().map(|s| json(s)).collect(); format!("[{},{},{},{l},{}]", c.join(","), x.c[6], x.c[7], g.iter().any(|a| a.starts_with(&format!("{}|", x.id())))) }).collect();
    format!("{{\"extras\":[{}]}}", v.join(","))
}
/// Liga ou desliga varios de uma vez. Os que valem para o PC todo passam por uma unica pergunta do Windows.
pub fn mudar(pasta: &Path, ids: &[&str], liga: bool) -> Result<(), String> { mudar_em(LISTA, pasta, ids, liga) }
fn mudar_em(t: &str, pasta: &Path, ids: &[&str], liga: bool) -> Result<(), String> {
    let arq = pasta.join("extras-antes.txt"); let mut g = guardado(pasta); let todos: Vec<Extra> = estados(t).into_iter().filter(|(x, l)| ids.contains(&x.id()) && (*l != liga)).map(|x| x.0).collect();
    let salvar = |g: &Vec<String>| if g.is_empty() { let _ = fs::remove_file(&arq); Ok(()) } else { gravar(&arq, &g.iter().map(|l| format!("{l}\r\n")).collect::<String>()).map_err(|e| e.to_string()) };
    if liga { for x in &todos { g.retain(|l| !l.starts_with(&format!("{}|", x.id()))); for i in &x.itens { if let Some(a) = agora(i) { g.push(format!("{}{a}", marca(x.id(), i))); } } } salvar(&g)?; }
    let mut erro = None; for x in todos.iter().filter(|x| !x.admin()) { if let Err(e) = fazer(x, &g, liga) { erro = Some(e); } }
    let adm: Vec<&str> = todos.iter().filter(|x| x.admin()).map(|x| x.id()).collect();
    if !adm.is_empty() { if let Err(e) = crate::cuida::admin(pasta, &format!("extras {} {}", liga as u8, adm.join(","))) { erro = Some(e); } }
    // o que nao mudou de verdade nao fica anotado como mudado; o que voltou sai da anotacao
    let real = estados(t); g.retain(|l| { let id = l.split('|').next().unwrap_or(""); !ids.contains(&id) || real.iter().any(|(x, l)| x.id() == id && *l) }); salvar(&g)?; motor::avisar();
    match erro { Some(e) => Err(e), None => Ok(()) }
}
pub fn desfazer(pasta: &Path) -> Result<usize, String> { let g = guardado(pasta); let mut ids: Vec<&str> = g.iter().filter_map(|l| l.split('|').next()).collect(); ids.dedup(); mudar(pasta, &ids, false).map(|_| ids.len()) }
fn fazer(x: &Extra, g: &[String], liga: bool) -> Result<(), String> {
    for i in &x.itens { if agora(i).is_none() { continue; } let m = marca(x.id(), i); let v = if liga { alvo(i, true) } else { g.iter().find_map(|l| l.strip_prefix(&m)).map(|s| s.to_string()).filter(|a| !ligado(i, a)).unwrap_or_else(|| alvo(i, false)) }; por(i, &v)?; } Ok(())
}
/// Lado administrador: so aceita ids da lista embutida e so mexe no que eles dizem.
pub fn como_admin(pasta: &Path, liga: bool, ids: &str) -> Result<(), String> { let g = guardado(pasta); let mut r = Ok(()); for x in ler(LISTA).iter().filter(|x| x.admin() && ids.split(',').any(|i| i == x.id())) { if let Err(e) = fazer(x, &g, liga) { r = Err(e); } } r }

#[cfg(test)]
mod testes {
    use super::*;
    const T: &str = "@a|g|i|c|A|sub|1|0\nr|Software\\SQLOS-Teste\\Um|X|d|0|-\nr|Software\\SQLOS-Teste\\Um|Y|d|1|0\n@b|g|i|c|B|sub|0|0\nr|Software\\SQLOS-Teste\\Dois|Z|s|novo|velho\n@c|g|i|c|C|sub|0|0\ns|ServicoQueNaoExiste|4|2\n";
    fn liga(id: &str) -> bool { estados(T).iter().find(|x| x.0.id() == id).map(|x| x.1).unwrap() }
    #[test] fn vai_e_volta() {
        let d = std::env::temp_dir().join("sqlos-teste-extras"); let _ = fs::remove_dir_all(&d); fs::create_dir_all(&d).unwrap();
        for (c, n) in [("Um", "X"), ("Um", "Y"), ("Dois", "Z")] { motor::gravar(&format!("Software\\SQLOS-Teste\\{c}"), n, "-", "").unwrap(); }
        motor::gravar(r"Software\SQLOS-Teste\Dois", "Z", "s", "meu").unwrap();
        assert_eq!(estados(T).len(), 2, "servico que nao existe nao aparece"); assert!(!liga("a") && !liga("b"));
        mudar_em(T, &d, &["a", "b"], true).unwrap(); assert!(liga("a") && liga("b")); assert_eq!(guardado(&d).len(), 3);
        mudar_em(T, &d, &["a", "b"], true).unwrap(); assert!(guardado(&d).iter().any(|l| l.ends_with("s|meu")), "ligar de novo nao perde o valor antigo");
        mudar_em(T, &d, &["b"], false).unwrap(); assert_eq!(valor(r"Software\SQLOS-Teste\Dois", "Z").unwrap(), "s|meu"); assert_eq!(guardado(&d).len(), 2);
        mudar_em(T, &d, &["a"], false).unwrap(); assert_eq!(valor(r"Software\SQLOS-Teste\Um", "X").unwrap(), "-|"); assert_eq!(valor(r"Software\SQLOS-Teste\Um", "Y").unwrap(), "-|"); assert!(guardado(&d).is_empty());
        // ja estava ligado antes do app: desligar usa o padrao do Windows
        motor::gravar(r"Software\SQLOS-Teste\Dois", "Z", "s", "novo").unwrap(); assert!(liga("b")); mudar_em(T, &d, &["b"], false).unwrap(); assert_eq!(valor(r"Software\SQLOS-Teste\Dois", "Z").unwrap(), "s|velho");
        let _ = fs::remove_dir_all(&d);
    }
    #[test] fn lista_certa() {
        let v = ler(LISTA); assert!(v.len() >= 12); for x in &v { assert_eq!(x.c.len(), 8, "{}", x.id()); assert!(!x.itens.is_empty()); let pc = x.itens.iter().any(|i| matches!(i, Item::Serv { .. } | Item::Hiber) || matches!(i, Item::Reg { chave, .. } if chave.starts_with(r"HKLM\"))); assert_eq!(pc, x.admin(), "{}", x.id()); }
        for i in v.iter().flat_map(|x| &x.itens) { assert!(ligado(i, &alvo(i, true))); assert!(!ligado(i, &alvo(i, false))); }
    }
}

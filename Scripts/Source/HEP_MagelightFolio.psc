Scriptname HEP_MagelightFolio extends Quest
{Optional Magelight UI page for the schematics folio: a portfolio of every learned drawing, plus the MCM's Recipes, Study and Settings.
Sits on HEP_MCMQuest beside HEP_MCM. Every Magelight call is in this script, so without Magelight HEP_MCM opens the plain folio instead.
Magelight keeps nothing in the save: the view, listeners and event registrations are redone on every load (Setup).}

string Property MOD_ID = "Hephaestus" AutoReadOnly
string Property VIEW_NAME = "folio" AutoReadOnly
int Property MIN_HOST = 11100 AutoReadOnly          ; 1.11.0, for SetLauncherEntry (packed MAJOR*10000 + MINOR*100 + PATCH)

int view = 0
bool ready = false
bool isOpen = false
string lastPayload = ""

; Called by HEP_MCM on init and on every game load. Returns true when the page can be used.
bool Function Setup()
    view = 0
    ready = false
    isOpen = false
    ; ask SKSE first: calling a Magelight function without Magelight installed writes an error to the log
    if SKSE.GetPluginVersion("Magelight") == -1
        return false
    endIf
    if Magelight.GetVersion() < MIN_HOST
        return false
    endIf
    if !Magelight.IsReady() || !Magelight.RegisterMod(MOD_ID, "Hephaestus Reimagined")
        Debug.Trace("HEP: Magelight portfolio not used: " + Magelight.GetLastError(MOD_ID))
        return false
    endIf
    ; manifest.json creates the view at data load. CreateView makes a new view on every call, so always look first.
    view = Magelight.FindView(MOD_ID, VIEW_NAME)
    if view == 0
        view = Magelight.CreateView(MOD_ID, VIEW_NAME, "views/folio/index.html", 0, 0, 0, 0, "popup")
    endIf
    if view == 0
        Debug.Trace("HEP: Magelight portfolio view not created: " + Magelight.GetLastError(MOD_ID))
        return false
    endIf
    Magelight.SetHibernate(view, 120000)            ; free the page's memory after two minutes hidden
    Magelight.RegisterListener(view, "hepClose")
    Magelight.RegisterListener(view, "hepTab")          ; the page asks for a tab's data when it is opened
    Magelight.RegisterListener(view, "hepSetting")      ; "showOther=1" / "showOther=0"
    Magelight.RegisterListener(view, "hepRescan")
    RegisterForModEvent("Magelight_JS_hepClose", "OnHepClose")
    RegisterForModEvent("Magelight_JS_hepTab", "OnHepTab")
    RegisterForModEvent("Magelight_JS_hepSetting", "OnHepSetting")
    RegisterForModEvent("Magelight_JS_hepRescan", "OnHepRescan")
    RegisterForModEvent("Magelight_ViewDomReady", "OnMlDomReady")
    RegisterForModEvent("Magelight_UIModeExited", "OnMlUIModeExited")
    RegisterForModEvent("Magelight_LauncherOpen", "OnMlLauncherOpen")
    ; a row in Magelight's own mod list (PageUp by default), so the portfolio can be opened without the power
    Magelight.SetLauncherEntry(view, "Schematics Portfolio", "", true, true)
    ready = true
    Debug.Trace("HEP: Magelight portfolio ready")
    return true
EndFunction

bool Function IsActive()
    return ready && view != 0
EndFunction

; Shows the portfolio with the learned list. False means use the plain folio instead.
bool Function Open(string a_payload)
    if !IsActive()
        return false
    endIf
    lastPayload = a_payload
    Magelight.Call(view, "hepSetLearned", a_payload)
    Magelight.Call(view, "hepShowTab", "folio")
    Magelight.ShowView(view, true)
    if !Magelight.RequestUIMode(view, true)         ; paused, cursor up; false when another page holds UI mode
        Magelight.ShowView(view, false)
        Debug.Trace("HEP: Magelight portfolio could not take UI mode: " + Magelight.GetLastError(MOD_ID))
        return false
    endIf
    isOpen = true
    return true
EndFunction

; Keeps a hidden page up to date (a recipe learned, the scan finished). The list is kept and sent again when the page wakes.
Function Refresh(string a_payload)
    lastPayload = a_payload
    if IsActive()
        Magelight.Call(view, "hepSetLearned", a_payload)
    endIf
EndFunction

; Sends anything else to the page: window.<a_function>(a_argument).
Function Send(string a_function, string a_argument)
    if IsActive()
        Magelight.Call(view, a_function, a_argument)
    endIf
EndFunction

Function Close()
    if !IsActive()
        return
    endIf
    if isOpen
        Magelight.ReleaseUIMode(MOD_ID)
    endIf
    Magelight.ShowView(view, false)
    isOpen = false
EndFunction

; ---------------------------------------------------------------- Magelight events (strArg = modId or modId|detail, numArg = view id)

Event OnHepClose(string eventName, string strArg, float numArg, Form sender)
    if numArg as int == view
        Close()
    endIf
EndEvent

Event OnHepTab(string eventName, string strArg, float numArg, Form sender)
    HEP_MCM mcm = Mcm()
    if numArg as int == view && mcm
        mcm.MagelightTab(strArg)
    endIf
EndEvent

Event OnHepSetting(string eventName, string strArg, float numArg, Form sender)
    HEP_MCM mcm = Mcm()
    if numArg as int == view && mcm
        mcm.MagelightSetting(strArg)
    endIf
EndEvent

Event OnHepRescan(string eventName, string strArg, float numArg, Form sender)
    HEP_MCM mcm = Mcm()
    if numArg as int == view && mcm
        mcm.MagelightRescan()
    endIf
EndEvent

HEP_MCM Function Mcm()
    return (self as Quest) as HEP_MCM
EndFunction

; Escape or Magelight's toggle key ended UI mode: hide the page too.
Event OnMlUIModeExited(string eventName, string strArg, float numArg, Form sender)
    if numArg as int == view
        isOpen = false
        Magelight.ShowView(view, false)
    endIf
EndEvent

; The page (re)loaded, e.g. after hibernating: send the list again.
Event OnMlDomReady(string eventName, string strArg, float numArg, Form sender)
    if numArg as int == view && lastPayload != ""
        Magelight.Call(view, "hepSetLearned", lastPayload)
    endIf
EndEvent

Event OnMlLauncherOpen(string eventName, string strArg, float numArg, Form sender)
    if numArg as int == view
        HEP_MCM mcm = Mcm()
        if mcm
            mcm.OpenFolio()
        endIf
    endIf
EndEvent

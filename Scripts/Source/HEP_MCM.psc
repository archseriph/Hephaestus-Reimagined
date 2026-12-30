Scriptname HEP_MCM extends SKI_ConfigBase
{Hephaestus recipe tracker: browse schematic progress and learned recipes. Needs SkyUI.}

; Parallel registries written by the Hephaestus Synthesis patcher (one entry per craftable item).
FormList Property HEP_SchematicItems Auto
FormList Property HEP_SchematicBooks Auto
FormList Property HEP_SchematicProgress Auto
FormList Property HEP_SchematicThreshold Auto
FormList Property HEP_SchematicPerks Auto
GlobalVariable Property HEP_ShowOtherBreakdowns Auto
Actor Property PlayerRef Auto
; filled only when tempering is learned by timed study
FormList Property HEP_StudiedItems Auto
FormList Property HEP_TrackedItems Auto
FormList Property HEP_MasteryPerks Auto
FormList Property HEP_ProgressGlobals Auto
FormList Property HEP_ThresholdGlobals Auto
float Property HEP_UnknownPatternMultiplier = 2.0 Auto
Message Property HEP_RecipeStudyRate Auto      ; its name is the recipe study hours per schematic; 0 = schematics only
FormList Property HEP_HouseItems Auto          ; schematic entries that are house plans: read, never studied
; Schematics folio (optional, filled by the patcher only when the folio setting is on; None otherwise)
FormList Property HEP_SchematicPlates Auto      ; parallel to HEP_SchematicItems: the drawing plate of each recipe
Container Property HEP_SchematicFolioBase Auto
Spell Property HEP_FolioSpell Auto

; the folio: one persistent container, kept under the player while open
ObjectReference folioRef

; DESIGN NOTE: a Papyrus call costs a lot on a busy install. The first version walked all ~2600 recipes (about
; 4 native calls each, twice) every time a page opened, which froze the menu for minutes. So now:
;  - a background scan classifies the recipes a few at a time and caches the result as bits,
;  - HEP_SchematicScript sends the "HEP_SchematicRead" mod event, which re-classifies just that recipe,
;  - opening a page only reads the cache, and only makes native calls for the rows it actually shows.

int PAGE_SIZE = 60
int MAX_ENTRIES = 3840          ; 128 ints x 30 bits

; filter state (persisted in the save)
int statusIdx = 0       ; 0 in progress, 1 learned, 2 all tracked
int categoryIdx = 0     ; 0 all, 1 weapons, 2 armor, 3 helmets, 4 shields, 5 jewelry, 6 food, 7 house plans
int pageIdx = 1
int maxPage = 1
int matchCount = 0

; scan cache: one bit per recipe, 30 bits per int so every value stays positive
int[] learnedBits
int[] startedBits
int[] catBits0
int[] catBits1
int[] catBits2
int[] pow2
int scanPos = 0
bool scanDone = false

; learned by reading, newest first, for the Magelight portfolio. unseenCount = how many are new since it was last opened.
Form[] recentItems
int unseenCount = 0

; schematic read waiting for the Book Menu to close
bool pendingRead = false
string pendingName

int oStatus
int oCategory
int oPage
int oMatches
int oShowOther
int oRescan
int oStudyPage
int studyPage = 1
int studyMaxPage = 1

string[] statusNames
string[] categoryNames

; ---------------------------------------------------------------- lifecycle

Event OnConfigInit()
    ModName = "Hephaestus"
    BuildPages()
    BuildNames()
    RegisterForModEvent("HEP_SchematicRead", "OnSchematicRead")
    StartScan()
    SetupMagelight()
EndEvent

Event OnGameReload()
    parent.OnGameReload()
    RegisterForModEvent("HEP_SchematicRead", "OnSchematicRead")
    ; running the patcher again can reorder the recipe lists, and the cache is stored by list position
    StartScan()
    SetupMagelight()      ; Magelight keeps nothing in the save, so its view is set up again on every load
EndEvent

Event OnConfigOpen()
    BuildPages()      ; the study style can change when the patcher is run again
    BuildNames()
EndEvent

Function BuildPages()
    if HEP_StudiedItems
        Pages = new string[3]
        Pages[0] = "Recipes"
        Pages[1] = "Tempering study"
        Pages[2] = "Settings"
    else
        Pages = new string[2]
        Pages[0] = "Recipes"
        Pages[1] = "Settings"
    endIf
EndFunction

Function BuildNames()
    statusNames = new string[3]
    statusNames[0] = "In progress"
    statusNames[1] = "Learned"
    statusNames[2] = "All tracked"
    categoryNames = new string[8]
    categoryNames[0] = "All"
    categoryNames[1] = "Weapons"
    categoryNames[2] = "Armor"
    categoryNames[3] = "Helmets"
    categoryNames[4] = "Shields"
    categoryNames[5] = "Jewelry"
    categoryNames[6] = "Food"
    categoryNames[7] = "House plans"
EndFunction

Actor Function Plr()
    if PlayerRef
        return PlayerRef
    endIf
    return Game.GetPlayer()
EndFunction

; Hours of study per schematic, or 0 when recipes are not learned by study.
float Function RecipeHours()
    if HEP_RecipeStudyRate
        return HEP_RecipeStudyRate.GetName() as float
    endIf
    return 0.0
EndFunction

; Whole hours of study still needed for recipe i.
int Function RecipeHoursLeft(int i, float a_rate)
    float need = (HEP_SchematicThreshold.GetAt(i) as GlobalVariable).GetValue()
    float have = (HEP_SchematicProgress.GetAt(i) as GlobalVariable).GetValue()
    return Math.Ceiling((need - have) * a_rate - 0.01)
EndFunction

; ---------------------------------------------------------------- bit cache (script instructions only, no native calls)

Function EnsureCache()
    if pow2.Length == 30 && learnedBits.Length == 128 && startedBits.Length == 128 && catBits0.Length == 128 && catBits1.Length == 128 && catBits2.Length == 128
        return
    endIf
    pow2 = new int[30]
    int v = 1
    int k = 0
    while k < 30
        pow2[k] = v
        v = v * 2
        k += 1
    endWhile
    learnedBits = new int[128]
    startedBits = new int[128]
    catBits0 = new int[128]
    catBits1 = new int[128]
    catBits2 = new int[128]
    scanPos = 0
    scanDone = false
EndFunction

bool Function GetBit(int[] bits, int i)
    return ((bits[i / 30] / pow2[i % 30]) % 2) == 1
EndFunction

Function SetBit(int[] bits, int i, bool on)
    int w = i / 30
    int p = pow2[i % 30]
    bool cur = ((bits[w] / p) % 2) == 1
    if on && !cur
        bits[w] = bits[w] + p
    elseIf !on && cur
        bits[w] = bits[w] - p
    endIf
EndFunction

int Function GetCategoryBits(int i)
    int c = 0
    if GetBit(catBits0, i)
        c += 1
    endIf
    if GetBit(catBits1, i)
        c += 2
    endIf
    if GetBit(catBits2, i)
        c += 4
    endIf
    return c
EndFunction

; 1 weapon, 2 armor, 3 helmet, 4 shield, 5 jewelry, 6 food, 7 house plan
int Function RecipeCategory(Form f)
    if !f
        return 2
    endIf
    int t = f.GetType()
    if t == 41
        return 1
    elseIf t == 46
        return 6
    elseIf t == 32
        return 7
    elseIf t == 26
        int mask = (f as Armor).GetSlotMask()
        if Math.LogicalAnd(mask, 0x00000200) != 0
            return 4
        elseIf Math.LogicalAnd(mask, 0x00000060) != 0
            return 5
        elseIf Math.LogicalAnd(mask, 0x00001003) != 0 && Math.LogicalAnd(mask, 0x0000008C) == 0
            return 3
        endIf
        return 2
    endIf
    return 2
EndFunction

; Works out whether recipe i is learned / in progress and stores it in the cache.
Function ClassifyIndex(int i)
    if i < 0 || i >= MAX_ENTRIES
        return
    endIf
    bool learned = false
    Perk p = HEP_SchematicPerks.GetAt(i) as Perk
    if p
        learned = Plr().HasPerk(p)
    endIf
    bool started = false
    GlobalVariable g = HEP_SchematicProgress.GetAt(i) as GlobalVariable
    if g
        started = g.GetValue() > 0.0
    endIf
    SetBit(learnedBits, i, learned)
    SetBit(startedBits, i, started)
    if learned || started
        int c = RecipeCategory(HEP_SchematicItems.GetAt(i))
        SetBit(catBits0, i, (c % 2) == 1)
        SetBit(catBits1, i, ((c / 2) % 2) == 1)
        SetBit(catBits2, i, ((c / 4) % 2) == 1)
        SyncReadFlag(HEP_SchematicBooks.GetAt(i), learned)
    endIf
EndFunction

; Optional (needs Dylbills Papyrus Functions): the inventory "read" eye on a schematic means "this pattern is learned,
; any further copy is useless". Reading a book makes the engine mark it read, so after every read the flag is put
; back to "not read" until the recipe is learned, then set to "read". The flag belongs to the book form, so it
; shows on every copy. Does nothing when the Dylbills plugin is not loaded.
Function SyncReadFlag(Form a_book, bool a_read)
    Book b = a_book as Book
    if !b
        return
    endIf
    if SKSE.GetPluginVersion("DbSkseFunctions") < 0
        return
    endIf
    DbSKSEFunctions.SetBookRead(b, a_read)
EndFunction

; ---------------------------------------------------------------- background scan + live updates

Function StartScan()
    if HEP_FolioSpell && !PlayerRef.HasSpell(HEP_FolioSpell)
        PlayerRef.AddSpell(HEP_FolioSpell, false)
    endIf
    EnsureCache()
    scanPos = 0
    scanDone = false
    RegisterForSingleUpdate(5.0)
EndFunction

Event OnUpdate()
    ; a schematic was opened: finish it once the Book Menu is gone (this timer does not run while a menu is open)
    bool again = false
    if pendingRead
        if UI.IsMenuOpen("Book Menu")
            again = true
        else
            ProcessPendingSchematic()
        endIf
    endIf
    EnsureCache()
    int total = HEP_SchematicItems.GetSize()
    int stop = scanPos + 15
    if stop > total
        stop = total
    endIf
    while scanPos < stop
        ClassifyIndex(scanPos)
        if HEP_SchematicPlates && GetBit(learnedBits, scanPos)
            AddPlate(scanPos, false)      ; catches up old saves and recipes learned another way
        endIf
        scanPos += 1
    endWhile
    if scanPos < total
        RegisterForSingleUpdate(0.6)
    else
        scanDone = true
        MagelightRefresh()
        if again
            RegisterForSingleUpdate(0.5)
        endIf
    endIf
EndEvent

; Called directly by HEP_SchematicScript when a schematic is opened (the Book Menu is still up). Remember which
; recipe it was and wait for the menu to close before touching the inventory.
Function SchematicOpened(string a_recipeName)
    Debug.Trace("HEP: schematic opened: " + a_recipeName)
    pendingRead = true
    pendingName = a_recipeName
    RegisterForMenu("Book Menu")
    RegisterForSingleUpdate(0.5)
EndFunction

Event OnMenuClose(string a_menuName)
    if a_menuName != "Book Menu"
        return
    endIf
    UnregisterForMenu("Book Menu")
    ProcessPendingSchematic()
EndEvent

; Counts the schematic that was opened. Reached from OnMenuClose or from OnUpdate, whichever sees the menu gone
; first; the pending state is cleared up front so the second one finds nothing to do.
Function ProcessPendingSchematic()
    if !pendingRead
        return
    endIf
    pendingRead = false
    string recipeName = pendingName
    pendingName = ""
    EnsureCache()
    ; The item script cannot tell us which book it is (its form properties are None on an inventory item), so find
    ; the schematic in the player's inventory by name and look it up in the registry.
    string prefix = "Schematic: " + recipeName + " ["
    int i = -1
    int n = PlayerRef.GetNumItems()
    int k = 0
    while k < n && i < 0
        Form f = PlayerRef.GetNthForm(k)
        if f && f.GetType() == 27
            if StringUtil.Find(f.GetName(), prefix) == 0
                i = HEP_SchematicBooks.Find(f)
            endIf
        endIf
        k += 1
    endWhile
    Debug.Trace("HEP: processing schematic " + recipeName + ", registry index " + i)
    if i < 0
        return
    endIf
    Form schematicBook = HEP_SchematicBooks.GetAt(i)
    if recipeName == ""
        recipeName = schematicBook.GetName()
    endIf
    PlayerRef.RemoveItem(schematicBook, 1, true)
    if PlayerRef.HasPerk(HEP_SchematicPerks.GetAt(i) as Perk)
        Debug.Notification(recipeName + ": recipe already known")
        DiscardSpares(schematicBook, recipeName)
        return
    endIf
    ; progress is counted in schematics. When recipes are learned by study, a found schematic takes one hour off.
    float amount = 1.0
    float rate = RecipeHours()
    if rate > 0.0 && !IsHousePlan(i)
        amount = 1.0 / rate
    endIf
    CountProgress(i, amount, recipeName, false)
EndFunction

bool Function IsHousePlan(int i)
    return HEP_HouseItems && HEP_HouseItems.Find(HEP_SchematicItems.GetAt(i)) >= 0
EndFunction

; Called by HEP_Study. Studying the item counts towards the same total as reading its schematics.
Function RecipeStudied(int i, float a_schematics)
    EnsureCache()
    CountProgress(i, a_schematics, HEP_SchematicItems.GetAt(i).GetName(), true)
EndFunction

; Adds to recipe i's progress and teaches it once complete.
Function CountProgress(int i, float a_amount, string a_name, bool a_studied)
    Perk craftingPerk = HEP_SchematicPerks.GetAt(i) as Perk
    if PlayerRef.HasPerk(craftingPerk)
        return
    endIf
    Form schematicBook = HEP_SchematicBooks.GetAt(i)
    GlobalVariable progressGlobal = HEP_SchematicProgress.GetAt(i) as GlobalVariable
    float threshold = (HEP_SchematicThreshold.GetAt(i) as GlobalVariable).GetValue()
    bool learnedNow = false
    float progress = progressGlobal.GetValue() + a_amount
    if progress >= threshold - 0.001
        progress = threshold
        learnedNow = true
    endIf
    progressGlobal.SetValue(progress)
    if learnedNow
        PlayerRef.AddPerk(craftingPerk)
        Debug.Notification("Recipe learned: " + a_name)
        if HEP_SchematicPlates
            AddPlate(i, true)
        endIf
        DiscardSpares(schematicBook, a_name)
    elseIf !a_studied
        if RecipeHours() > 0.0
            Debug.Notification(a_name + ": " + RecipeHoursLeft(i, RecipeHours()) + " h of study left")
        else
            Debug.Notification(a_name + " schematics: " + (progress as int) + "/" + (threshold as int))
        endIf
    endIf
    Debug.Trace("HEP: recipe progress: " + a_name + " " + progress + "/" + threshold)
    ClassifyIndex(i)
    if learnedNow
        NoteLearned(HEP_SchematicItems.GetAt(i))
        MagelightRefresh()
    endIf
EndFunction

; ---------------------------------------------------------------- schematics folio

ObjectReference Function GetFolio()
    if !folioRef && HEP_SchematicFolioBase
        ; persistent, so it and its plates survive cell resets; it only needs to exist, not to be seen
        folioRef = PlayerRef.PlaceAtMe(HEP_SchematicFolioBase, 1, true, false)
        folioRef.MoveTo(PlayerRef, 0.0, 0.0, -2000.0)
    endIf
    return folioRef
EndFunction

; Puts recipe i's plate in the folio, unless the folio or the player already has one.
Function AddPlate(int i, bool a_tell)
    Form plate = HEP_SchematicPlates.GetAt(i)
    ObjectReference folio = GetFolio()
    if !plate || !folio
        return
    endIf
    if folio.GetItemCount(plate) > 0 || PlayerRef.GetItemCount(plate) > 0
        return
    endIf
    folio.AddItem(plate, 1, true)
    if a_tell
        Debug.Notification("Drawing added to your Schematics Folio")
    endIf
EndFunction

; Called by HEP_FolioPower (and Magelight's mod list). Opens the Magelight portfolio when Magelight is installed and the
; page can open; otherwise the plain folio, the same way the study satchel opens.
Function OpenFolio()
    HEP_MagelightFolio ml = MagelightFolio()
    if ml && ml.IsActive() && ml.Open(LearnedPayload())
        unseenCount = 0       ; the badges stay on the page until the next list is sent
        SendSettings(ml)      ; also shows the Study tab when tempering study is on
        return
    endIf
    ObjectReference folio = GetFolio()
    if !folio
        return
    endIf
    folio.MoveTo(PlayerRef, 0.0, 0.0, -2000.0)
    folio.Activate(PlayerRef)
EndFunction

; ---------------------------------------------------------------- Magelight portfolio (optional)

HEP_MagelightFolio Function MagelightFolio()
    return (self as Quest) as HEP_MagelightFolio      ; None when the patcher didn't add the script
EndFunction

Function SetupMagelight()
    HEP_MagelightFolio ml = MagelightFolio()
    if ml
        ml.Setup()
    endIf
EndFunction

; Keeps the page's list current. Builds nothing unless the page is in use.
Function MagelightRefresh()
    HEP_MagelightFolio ml = MagelightFolio()
    if ml && ml.IsActive()
        ml.Refresh(LearnedPayload())
    endIf
EndFunction

; Forms, not list positions: running the patcher again can reorder the lists.
Function NoteLearned(Form a_item)
    if !a_item
        return
    endIf
    if recentItems.Length != 32
        recentItems = new Form[32]
    endIf
    int k = 31
    while k > 0
        recentItems[k] = recentItems[k - 1]
        k -= 1
    endWhile
    recentItems[0] = a_item
    if unseenCount < 32
        unseenCount += 1
    endIf
EndFunction

; "total|done|learned words|started words|unseen:index,index" (30 recipes per word; indices newest first), so the page
; knows what is learned without Papyrus building a long list of names.
string Function LearnedPayload()
    EnsureCache()
    int total = HEP_SchematicItems.GetSize()
    if total > MAX_ENTRIES
        total = MAX_ENTRIES
    endIf
    string s = total + "|"
    if scanDone
        s += "1|"
    else
        s += "0|"
    endIf
    int words = (total + 29) / 30
    s += JoinWords(learnedBits, words) + "|" + JoinWords(startedBits, words) + "|" + unseenCount + ":"
    int k = 0
    while k < recentItems.Length
        if recentItems[k]
            s += HEP_SchematicItems.Find(recentItems[k]) + ","
        endIf
        k += 1
    endWhile
    return s
EndFunction

string Function JoinWords(int[] bits, int words)
    string s = ""
    int w = 0
    while w < words
        if w > 0
            s += ","
        endIf
        s += bits[w]
        w += 1
    endWhile
    return s
EndFunction

; The page asks for a tab's data when the player opens that tab, so nothing is read for tabs nobody looks at.
Function MagelightTab(string a_tab)
    HEP_MagelightFolio ml = MagelightFolio()
    if !ml || !ml.IsActive()
        return
    endIf
    EnsureCache()
    if a_tab == "recipes"
        SendProgress(ml)
    elseIf a_tab == "study"
        SendStudy(ml)
    elseIf a_tab == "settings"
        SendSettings(ml)
    endIf
EndFunction

; Schematics read / needed for recipes in progress only, 40 per call, as "index:read:needed;"
Function SendProgress(HEP_MagelightFolio ml)
    int total = HEP_SchematicItems.GetSize()
    if total > MAX_ENTRIES
        total = MAX_ENTRIES
    endIf
    int words = (total + 29) / 30
    float hours = RecipeHours()
    if hours > 0.0
        ml.Send("hepBeginProgress", "hours")
    else
        ml.Send("hepBeginProgress", "")
    endIf
    string chunk = ""
    int inChunk = 0
    int w = 0
    while w < words
        if startedBits[w] != 0
            int i = w * 30
            int stop = i + 30
            if stop > total
                stop = total
            endIf
            while i < stop
                if GetBit(startedBits, i) && !GetBit(learnedBits, i)
                    GlobalVariable need = HEP_SchematicThreshold.GetAt(i) as GlobalVariable
                    GlobalVariable have = HEP_SchematicProgress.GetAt(i) as GlobalVariable
                    if need && have
                        if hours > 0.0
                            int allHours = Math.Ceiling(need.GetValue() * hours - 0.01)
                            chunk += i + ":" + (allHours - RecipeHoursLeft(i, hours)) + ":" + allHours + ";"
                        else
                            chunk += i + ":" + (have.GetValue() as int) + ":" + (need.GetValue() as int) + ";"
                        endIf
                        inChunk += 1
                        if inChunk >= 40
                            ml.Send("hepAddProgress", chunk)
                            chunk = ""
                            inChunk = 0
                        endIf
                    endIf
                endIf
                i += 1
            endWhile
        endIf
        w += 1
    endWhile
    if chunk != ""
        ml.Send("hepAddProgress", chunk)
    endIf
    ml.Send("hepEndProgress", "")
EndFunction

; Studied items, newest first: "name|tempering text|recipe index". The page splits on the last two "|".
Function SendStudy(HEP_MagelightFolio ml)
    if !HEP_StudiedItems
        ml.Send("hepBeginStudy", "off")
        return
    endIf
    ml.Send("hepBeginStudy", "")
    int total = HEP_StudiedItems.GetSize()
    int i = total - 1
    int sent = 0
    while i >= 0 && sent < 300
        Form item = HEP_StudiedItems.GetAt(i)
        if item
            ml.Send("hepAddStudy", item.GetName() + "|" + StudyValue(item) + "|" + HEP_SchematicItems.Find(item))
            sent += 1
        endIf
        i -= 1
    endWhile
    ml.Send("hepEndStudy", total as string)
EndFunction

; "hasShowOther|showOther|scan percent|study on"
Function SendSettings(HEP_MagelightFolio ml)
    string s = "0|0|"
    if HEP_ShowOtherBreakdowns
        if HEP_ShowOtherBreakdowns.GetValue() >= 1.0
            s = "1|1|"
        else
            s = "1|0|"
        endIf
    endIf
    if scanDone
        s += "100|"
    else
        s += ((scanPos * 100) / (HEP_SchematicItems.GetSize() + 1)) + "|"
    endIf
    if HEP_StudiedItems
        s += "1"
    else
        s += "0"
    endIf
    ml.Send("hepSetSettings", s)
EndFunction

; The same toggle as the SkyUI Settings page.
Function MagelightSetting(string a_setting)
    if a_setting == "showOther=1" && HEP_ShowOtherBreakdowns
        HEP_ShowOtherBreakdowns.SetValue(1.0)
    elseIf a_setting == "showOther=0" && HEP_ShowOtherBreakdowns
        HEP_ShowOtherBreakdowns.SetValue(0.0)
    endIf
    HEP_MagelightFolio ml = MagelightFolio()
    if ml && ml.IsActive()
        SendSettings(ml)
    endIf
EndFunction

; The same as the SkyUI "Rescan all recipes" button. The page gets the new lists when the scan finishes.
Function MagelightRescan()
    StartScan()
    HEP_MagelightFolio ml = MagelightFolio()
    if ml && ml.IsActive()
        ml.Refresh(LearnedPayload())
        SendSettings(ml)
    endIf
EndFunction

; A learned pattern makes every other copy of that schematic useless: remove them all from the player's inventory
; (schematics are worth 0 gold, so nothing of value is lost).
Function DiscardSpares(Form a_book, string a_recipeName)
    int spare = PlayerRef.GetItemCount(a_book)
    if spare > 0
        PlayerRef.RemoveItem(a_book, spare, true)
        Debug.Notification(spare + " spare " + a_recipeName + " schematic(s) discarded")
    endIf
EndFunction

; Kept for compatibility: the old script sent "HEP_SchematicRead" after counting. a_progress is the progress global.
Function OnSchematicRead(Form a_sender, Form a_progress)
    EnsureCache()
    int i = HEP_SchematicProgress.Find(a_progress)
    if i >= 0
        ClassifyIndex(i)
    endIf
EndFunction

; ---------------------------------------------------------------- filtering

; True when recipe i passes the status and type filters. Cache reads only, except the type check on tracked items.
bool Function Matches(int i)
    bool learned = GetBit(learnedBits, i)
    bool started = GetBit(startedBits, i)
    if statusIdx == 0
        if learned || !started
            return false
        endIf
    elseIf statusIdx == 1
        if !learned
            return false
        endIf
    else
        if !learned && !started
            return false
        endIf
    endIf
    if categoryIdx > 0 && GetCategoryBits(i) != categoryIdx
        return false
    endIf
    return true
EndFunction

; ---------------------------------------------------------------- pages

Event OnPageReset(string page)
    if page == ""
        return
    endIf

    EnsureCache()
    ; forget the other pages' option ids, they are reused
    oStatus = -1
    oCategory = -1
    oPage = -1
    oShowOther = -1
    oRescan = -1
    oStudyPage = -1
    if page == "Settings"
        ShowSettings()
    elseIf page == "Tempering study"
        ShowStudy()
    else
        ShowRecipes()
    endIf
EndEvent

; Items the player has studied, newest first. The list is short, so it is read directly.
Function ShowStudy()
    SetCursorFillMode(LEFT_TO_RIGHT)
    int total = HEP_StudiedItems.GetSize()
    if total == 0
        AddHeaderOption("Nothing studied yet")
        AddEmptyOption()
        AddTextOption("Use the Study Item power", "", OPTION_FLAG_DISABLED)
        return
    endIf
    studyMaxPage = ((total - 1) / PAGE_SIZE) + 1
    if studyPage > studyMaxPage
        studyPage = studyMaxPage
    endIf
    oStudyPage = AddSliderOption("Page (of " + studyMaxPage + ")", studyPage, "{0}")
    AddTextOption("Items studied", total, OPTION_FLAG_DISABLED)
    AddHeaderOption("Item")
    AddHeaderOption("Tempering")

    int i = total - 1 - (studyPage - 1) * PAGE_SIZE
    int shown = 0
    while i >= 0 && shown < PAGE_SIZE
        AddStudyRow(HEP_StudiedItems.GetAt(i))
        i -= 1
        shown += 1
    endWhile
EndFunction

Function AddStudyRow(Form a_item)
    if !a_item
        return
    endIf
    AddTextOption(a_item.GetName(), StudyValue(a_item), OPTION_FLAG_DISABLED)
EndFunction

; The tempering text for one studied item, shared with the Magelight Study tab.
string Function StudyValue(Form a_item)
    int t = HEP_TrackedItems.Find(a_item)
    if t < 0
        return "No longer tracked"
    endIf
    string value
    if Plr().HasPerk(HEP_MasteryPerks.GetAt(t) as Perk)
        value = "Mastered"
    else
        float need = (HEP_ThresholdGlobals.GetAt(t) as GlobalVariable).GetValue()
        float have = (HEP_ProgressGlobals.GetAt(t) as GlobalVariable).GetValue()
        float rate = 1.0
        int s = HEP_SchematicItems.Find(a_item)
        if s >= 0 && RecipeHours() <= 0.0      ; recipes learned by study come before tempering: no penalty
            if !Plr().HasPerk(HEP_SchematicPerks.GetAt(s) as Perk)
                rate = HEP_UnknownPatternMultiplier
            endIf
        endIf
        int hoursLeft = Math.Ceiling((need - have) * rate - 0.01)
        if hoursLeft < 0
            hoursLeft = 0
        endIf
        value = hoursLeft + " h left"
        if rate > 1.0
            value += " (no pattern)"
        endIf
    endIf
    return value
EndFunction

Function ShowSettings()
    SetCursorFillMode(TOP_TO_BOTTOM)
    ; only filled when the patch adds smelter recipes and hides other mods' ones
    if HEP_ShowOtherBreakdowns
        AddHeaderOption("Smelter")
        bool showOther = HEP_ShowOtherBreakdowns.GetValue() >= 1.0
        oShowOther = AddToggleOption("Show other mods' breakdown recipes", showOther)
        AddEmptyOption()
    endIf
    AddHeaderOption("Recipe cache")
    oRescan = AddTextOption("Rescan all recipes", "Run", 0)

    int total = HEP_SchematicItems.GetSize()
    int learned = 0
    int started = 0
    int w = 0
    int words = (total + 29) / 30
    if words > 128
        words = 128
    endIf
    while w < words
        if learnedBits[w] != 0 || startedBits[w] != 0
            int i = w * 30
            int stop = i + 30
            if stop > total
                stop = total
            endIf
            while i < stop
                if GetBit(learnedBits, i)
                    learned += 1
                elseIf GetBit(startedBits, i)
                    started += 1
                endIf
                i += 1
            endWhile
        endIf
        w += 1
    endWhile
    AddHeaderOption("Totals")
    AddTextOption("Craftable items with a schematic", total, OPTION_FLAG_DISABLED)
    AddTextOption("Recipes learned", learned, OPTION_FLAG_DISABLED)
    AddTextOption("Recipes in progress", started, OPTION_FLAG_DISABLED)
    if scanDone
        AddTextOption("Recipe scan", "Done", OPTION_FLAG_DISABLED)
    else
        AddTextOption("Recipe scan", ((scanPos * 100) / (total + 1)) + "%", OPTION_FLAG_DISABLED)
    endIf
EndFunction

Function ShowRecipes()
    int total = HEP_SchematicItems.GetSize()
    int words = (total + 29) / 30
    if words > 128
        words = 128
    endIf

    ; pass 1: count the matches so the page slider has a range. Words with nothing tracked are skipped whole.
    matchCount = 0
    int w = 0
    while w < words
        if learnedBits[w] != 0 || startedBits[w] != 0
            int i = w * 30
            int stop = i + 30
            if stop > total
                stop = total
            endIf
            while i < stop
                if Matches(i)
                    matchCount += 1
                endIf
                i += 1
            endWhile
        endIf
        w += 1
    endWhile
    maxPage = ((matchCount - 1) / PAGE_SIZE) + 1
    if maxPage < 1
        maxPage = 1
    endIf
    if pageIdx > maxPage
        pageIdx = maxPage
    endIf
    if pageIdx < 1
        pageIdx = 1
    endIf

    SetCursorFillMode(LEFT_TO_RIGHT)
    oStatus = AddMenuOption("Show", statusNames[statusIdx])
    oCategory = AddMenuOption("Type", categoryNames[categoryIdx])
    oPage = AddSliderOption("Page (of " + maxPage + ")", pageIdx, "{0}")
    oMatches = AddTextOption("Recipes listed", matchCount, OPTION_FLAG_DISABLED)

    if !scanDone
        AddHeaderOption("Still scanning recipes (" + ((scanPos * 100) / (total + 1)) + "%)")
        AddHeaderOption("Reopen this page in a moment")
    endIf
    if matchCount == 0
        AddHeaderOption("Nothing matches this filter")
        AddEmptyOption()
        return
    endIf
    AddHeaderOption("Recipe")
    AddHeaderOption("Schematics / status")

    ; pass 2: list this page
    int first = (pageIdx - 1) * PAGE_SIZE
    int seen = 0
    int shown = 0
    w = 0
    while w < words && shown < PAGE_SIZE
        if learnedBits[w] != 0 || startedBits[w] != 0
            int j = w * 30
            int stop2 = j + 30
            if stop2 > total
                stop2 = total
            endIf
            while j < stop2 && shown < PAGE_SIZE
                if Matches(j)
                    if seen >= first
                        AddRecipeRow(j)
                        shown += 1
                    endIf
                    seen += 1
                endIf
                j += 1
            endWhile
        endIf
        w += 1
    endWhile
EndFunction

Function AddRecipeRow(int i)
    Form f = HEP_SchematicItems.GetAt(i)
    string label = ""
    if f
        label = f.GetName()
    endIf
    if label == ""
        label = "(unnamed)"
    endIf
    string value
    if GetBit(learnedBits, i)
        value = "Learned"
    elseIf RecipeHours() > 0.0
        value = RecipeHoursLeft(i, RecipeHours()) + " h of study left"
    else
        float need = (HEP_SchematicThreshold.GetAt(i) as GlobalVariable).GetValue()
        float have = (HEP_SchematicProgress.GetAt(i) as GlobalVariable).GetValue()
        value = (have as int) + " / " + (need as int)
    endIf
    AddTextOption(label, value, OPTION_FLAG_DISABLED)
EndFunction

; ---------------------------------------------------------------- input

Event OnOptionMenuOpen(int option)
    if option == oStatus
        SetMenuDialogOptions(statusNames)
        SetMenuDialogStartIndex(statusIdx)
        SetMenuDialogDefaultIndex(0)
    elseIf option == oCategory
        SetMenuDialogOptions(categoryNames)
        SetMenuDialogStartIndex(categoryIdx)
        SetMenuDialogDefaultIndex(0)
    endIf
EndEvent

Event OnOptionMenuAccept(int option, int index)
    if index < 0
        return
    endIf
    if option == oStatus
        statusIdx = index
    elseIf option == oCategory
        categoryIdx = index
    else
        return
    endIf
    pageIdx = 1
    ForcePageReset()
EndEvent

Event OnOptionSliderOpen(int option)
    if option == oStudyPage
        SetSliderDialogStartValue(studyPage)
        SetSliderDialogDefaultValue(1)
        SetSliderDialogRange(1, studyMaxPage)
        SetSliderDialogInterval(1)
    elseIf option == oPage
        SetSliderDialogStartValue(pageIdx)
        SetSliderDialogDefaultValue(1)
        SetSliderDialogRange(1, maxPage)
        SetSliderDialogInterval(1)
    endIf
EndEvent

Event OnOptionSliderAccept(int option, float value)
    if option == oStudyPage
        studyPage = value as int
        ForcePageReset()
    elseIf option == oPage
        pageIdx = value as int
        ForcePageReset()
    endIf
EndEvent

Event OnOptionSelect(int option)
    if option == oShowOther
        bool nowShown = HEP_ShowOtherBreakdowns.GetValue() < 1.0
        if nowShown
            HEP_ShowOtherBreakdowns.SetValue(1.0)
        else
            HEP_ShowOtherBreakdowns.SetValue(0.0)
        endIf
        SetToggleOptionValue(option, nowShown)
    elseIf option == oRescan
        StartScan()
        SetTextOptionValue(option, "Started")
    endIf
EndEvent

Event OnOptionDefault(int option)
    if option == oShowOther
        HEP_ShowOtherBreakdowns.SetValue(0.0)
        SetToggleOptionValue(option, false)
    endIf
EndEvent

Event OnOptionHighlight(int option)
    if option == oStatus
        SetInfoText("Filter recipes by how far along you are. A recipe unlocks once you have read enough of its schematics, or studied the item long enough if your patch allows it.")
    elseIf option == oCategory
        SetInfoText("Filter recipes by item type.")
    elseIf option == oPage
        SetInfoText("Recipes are listed " + PAGE_SIZE + " per page, sorted as the patcher generated them.")
    elseIf option == oShowOther
        SetInfoText("Other mods (e.g. Paths of Empyrean) add smelter recipes that break down the same items Hephaestus turns into schematics. They are hidden by default so each item has one smelter entry. Turn this on to bring them back.")
    elseIf option == oRescan
        SetInfoText("Re-checks every recipe in the background (about a minute). Normally not needed: reading a schematic updates its recipe immediately.")
    endIf
EndEvent

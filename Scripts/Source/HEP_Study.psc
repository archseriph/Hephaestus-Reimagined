Scriptname HEP_Study extends Quest
{The Study Item power opens a satchel. One item goes in, to be studied for a number of hours (learning its recipe, if
recipes are learned by study, then how to temper it) or taken apart for a schematic.}

FormList Property HEP_TrackedItems Auto
FormList Property HEP_MasteryPerks Auto
FormList Property HEP_ProgressGlobals Auto        ; hours studied, counted as if the pattern were known
FormList Property HEP_ThresholdGlobals Auto       ; hours needed with the pattern known
FormList Property HEP_SchematicItems Auto
FormList Property HEP_SchematicPerks Auto
FormList Property HEP_SchematicBooks Auto
FormList Property HEP_Smelters Auto
bool Property HEP_NeedsSmelter = false Auto
Message Property HEP_ActionMessage Auto           ; study it or take it apart
GlobalVariable Property HEP_CanStudy Auto         ; hides the "Study it" button
FormList Property HEP_AddonKeys Auto              ; armor addons of enchanted armor ...
FormList Property HEP_AddonBases Auto             ; ... and the base item each one stands for
FormList Property HEP_VariantItems Auto           ; armor the addon does not settle ...
FormList Property HEP_VariantBases Auto           ; ... and its base item
FormList Property HEP_StudiedItems Auto           ; filled here, listed in the MCM
GlobalVariable Property HEP_StudyRemaining Auto   ; read by the hour buttons
float Property HEP_UnknownPatternMultiplier = 2.0 Auto
Spell Property HEP_StudySpell Auto
Container Property HEP_StudySatchelBase Auto
Message Property HEP_StudyMessage Auto
Message Property HEP_StudyMessageUnknown Auto
GlobalVariable Property GameHour Auto
Actor Property PlayerRef Auto
FormList Property HEP_SchematicProgress Auto
FormList Property HEP_SchematicThreshold Auto
Message Property HEP_PatternMessage Auto          ; how long to study for the recipe
Message Property HEP_RecipeStudyRate Auto         ; its name is the hours per schematic; 0 = schematics only
FormList Property HEP_BenchTempering Auto         ; not empty: tempering is learned at the bench, not here

bool busy
ObjectReference satchel

Event OnInit()
    Setup()
EndEvent

; Runs at the start and after every load: gives the power, and hands back anything a broken session left behind.
Function Setup()
    ReturnSatchel()
    busy = false
    if PlayerRef && HEP_StudySpell && !PlayerRef.HasSpell(HEP_StudySpell)
        PlayerRef.AddSpell(HEP_StudySpell)
    endIf
EndFunction

; Called by the power. The work runs from an update so it does not hang on the magic effect.
Function BeginStudy()
    if busy
        return
    endIf
    if PlayerRef.IsInCombat()
        Debug.Notification("You cannot study while fighting.")
        return
    endIf
    if PlayerRef.IsTrespassing()
        Debug.Notification("You cannot settle down to study where you are trespassing.")
        return
    endIf
    busy = true
    RegisterForSingleUpdate(0.1)
EndFunction

Event OnUpdate()
    UseSatchel()
    ReturnSatchel()      ; whatever is still inside goes back
    busy = false
EndEvent

; The item stays in the satchel until it is known what happens to it.
Function UseSatchel()
    Form item = AskForItem()
    if !item
        return
    endIf

    int t = FindIn(HEP_TrackedItems, item)
    if HEP_BenchTempering && HEP_BenchTempering.GetSize() > 0
        t = -1
    endIf
    bool canStudy = false
    if t >= 0
        canStudy = !PlayerRef.HasPerk(HEP_MasteryPerks.GetAt(t) as Perk)
    endIf
    int s = FindIn(HEP_SchematicItems, item)
    ; recipes learned by study: the recipe comes first, and nothing is taken apart
    float rate = 0.0
    if HEP_RecipeStudyRate
        rate = HEP_RecipeStudyRate.GetName() as float
    endIf
    if rate > 0.0 && s >= 0
        if !PlayerRef.HasPerk(HEP_SchematicPerks.GetAt(s) as Perk)
            ReturnSatchel()
            StudyRecipe(s, rate)
            return
        endIf
    endIf
    bool canTakeApart = false
    if s >= 0
        canTakeApart = !PlayerRef.HasPerk(HEP_SchematicPerks.GetAt(s) as Perk)
    endIf

    if canTakeApart && HEP_NeedsSmelter && !(item as Potion)
        if !Game.FindClosestReferenceOfAnyTypeInListFromRef(HEP_Smelters, PlayerRef, 600.0)
            canTakeApart = false
            Debug.Notification("Taking it apart needs a smelter nearby.")
            if !canStudy
                return
            endIf
        endIf
    endIf

    if canTakeApart
        ; destroying something is always asked about first
        HEP_CanStudy.SetValue((canStudy as int) as float)
        int choice = HEP_ActionMessage.Show()
        if choice == 2
            TakeApart(item, s)
            return
        endIf
        if choice != 1
            return
        endIf
    endIf

    ReturnSatchel()
    if canStudy
        Study(t)
    elseIf t >= 0
        Debug.Notification("You already know how to temper " + HEP_TrackedItems.GetAt(t).GetName() + ".")
    elseIf s >= 0
        Debug.Notification("You already know how " + HEP_SchematicItems.GetAt(s).GetName() + " is made.")
    else
        Debug.Notification("There is nothing to learn from " + item.GetName() + ".")
    endIf
EndFunction

; Destroys the item in the satchel and hands over one schematic for it.
Function TakeApart(Form a_item, int s)
    ObjectReference bag = satchel
    Form schematicBook = HEP_SchematicBooks.GetAt(s)
    if !bag || !schematicBook
        return
    endIf
    if bag.GetItemCount(a_item) < 1
        return
    endIf
    bag.RemoveItem(a_item, 1, true)
    PlayerRef.AddItem(schematicBook, 1)
EndFunction

; Study towards the recipe. It fills the same count as reading schematics, a_rate hours to each one.
Function StudyRecipe(int s, float a_rate)
    Form baseItem = HEP_SchematicItems.GetAt(s)
    GlobalVariable have = HEP_SchematicProgress.GetAt(s) as GlobalVariable
    GlobalVariable need = HEP_SchematicThreshold.GetAt(s) as GlobalVariable
    HEP_MCM mcm = Quest.GetQuest("HEP_MCMQuest") as HEP_MCM
    if !have || !need || !mcm
        return
    endIf
    float schematics = need.GetValue()
    int hoursTotal = Math.Ceiling(schematics * a_rate - 0.01)
    int hoursLeft = Math.Ceiling((schematics - have.GetValue()) * a_rate - 0.01)
    if hoursLeft <= 0
        mcm.RecipeStudied(s, schematics)
        return
    endIf

    HEP_StudyRemaining.SetValue(hoursLeft)
    int choice = HEP_PatternMessage.Show(hoursLeft, hoursTotal)
    if choice <= 0
        return
    endIf
    int hours = choice
    if choice > 7 || hours > hoursLeft      ; button 8 is "Until finished"
        hours = hoursLeft
    endIf

    PassTime(hours)

    float gained = hours / a_rate
    if hours >= hoursLeft
        gained = schematics      ; finished: no rounding left over
    endIf
    mcm.RecipeStudied(s, gained)
    if !PlayerRef.HasPerk(HEP_SchematicPerks.GetAt(s) as Perk)
        int after = Math.Ceiling((schematics - have.GetValue()) * a_rate - 0.01)
        Debug.Notification(baseItem.GetName() + ": " + after + " more hour(s) of study to learn the recipe")
    endIf
EndFunction

Function Study(int i)
    Form baseItem = HEP_TrackedItems.GetAt(i)
    Perk masteryPerk = HEP_MasteryPerks.GetAt(i) as Perk
    GlobalVariable doneGlobal = HEP_ProgressGlobals.GetAt(i) as GlobalVariable
    float needed = (HEP_ThresholdGlobals.GetAt(i) as GlobalVariable).GetValue()
    float done = doneGlobal.GetValue()
    ; not knowing how it is made makes every hour count for less
    float rate = 1.0
    Message ask = HEP_StudyMessage
    if !KnowsPattern(baseItem)
        rate = HEP_UnknownPatternMultiplier
        ask = HEP_StudyMessageUnknown
    endIf

    int hoursLeft = Math.Ceiling((needed - done) * rate - 0.01)
    int hoursTotal = Math.Ceiling(needed * rate - 0.01)
    if hoursLeft <= 0
        ; enough was already studied, for instance before the pattern was learned
        Finish(i, baseItem, masteryPerk, doneGlobal, needed)
        return
    endIf

    HEP_StudyRemaining.SetValue(hoursLeft)
    int choice = ask.Show(hoursLeft, hoursTotal)
    if choice <= 0
        return
    endIf
    int hours = choice
    if choice > 7 || hours > hoursLeft      ; button 8 is "Until finished"
        hours = hoursLeft
    endIf

    PassTime(hours)

    done += hours / rate
    if HEP_StudiedItems.Find(baseItem) < 0
        HEP_StudiedItems.AddForm(baseItem)
    endIf
    if done >= needed - 0.01
        Finish(i, baseItem, masteryPerk, doneGlobal, needed)
    else
        doneGlobal.SetValue(done)
        int after = Math.Ceiling((needed - done) * rate - 0.01)
        Debug.Notification(baseItem.GetName() + ": " + after + " more hour(s) of study")
    endIf
EndFunction

Function Finish(int i, Form a_item, Perk a_perk, GlobalVariable a_done, float a_needed)
    a_done.SetValue(a_needed)
    if HEP_StudiedItems.Find(a_item) < 0
        HEP_StudiedItems.AddForm(a_item)
    endIf
    PlayerRef.AddPerk(a_perk)
    Debug.Notification("Mastered tempering: " + a_item.GetName())
EndFunction

; Where an item sits in a list. An enchanted version counts as the plain item it is built on.
int Function FindIn(FormList a_list, Form a_item)
    int i = a_list.Find(a_item)
    if i >= 0
        return i
    endIf
    Form plain = PlainVersion(a_item)
    if plain
        return a_list.Find(plain)
    endIf
    return -1
EndFunction

Form Function PlainVersion(Form a_item)
    Weapon asWeapon = a_item as Weapon
    if asWeapon
        return asWeapon.GetTemplate()
    endIf
    Armor asArmor = a_item as Armor
    if !asArmor
        return None
    endIf
    int v = HEP_VariantItems.Find(asArmor)
    if v >= 0
        return HEP_VariantBases.GetAt(v)
    endIf
    if asArmor.GetEnchantment()
        int p = HEP_AddonKeys.Find(asArmor.GetNthArmorAddon(0))
        if p >= 0
            return HEP_AddonBases.GetAt(p)
        endIf
    endIf
    return None
EndFunction

; Items without a schematic (most artifacts) have no pattern to learn, so they count as known.
bool Function KnowsPattern(Form a_item)
    int s = HEP_SchematicItems.Find(a_item)
    if s < 0
        return true
    endIf
    return PlayerRef.HasPerk(HEP_SchematicPerks.GetAt(s) as Perk)
EndFunction

; Opens the satchel, closes it as soon as something is put in and says what that was.
Form Function AskForItem()
    ObjectReference bag = PlayerRef.PlaceAtMe(HEP_StudySatchelBase, 1, false, true)
    if !bag
        return None
    endIf
    ; it only needs to exist, not to be seen
    bag.MoveTo(PlayerRef, 0.0, 0.0, -2000.0)
    bag.Enable()
    satchel = bag
    bag.Activate(PlayerRef)

    ; WaitMenuMode() keeps counting while the menu has the game paused.
    int tries = 0
    while tries < 20 && !UI.IsMenuOpen("ContainerMenu") && bag.GetNumItems() == 0
        Utility.WaitMenuMode(0.1)
        tries += 1
    endWhile
    while UI.IsMenuOpen("ContainerMenu")
        if bag.GetNumItems() > 0
            CloseSatchelMenu()
        endIf
        Utility.WaitMenuMode(0.1)
    endWhile

    if bag.GetNumItems() > 0
        return bag.GetNthForm(0)
    endIf
    return None
EndFunction

Function CloseSatchelMenu()
    ; the same thing the menu's own exit button does
    UI.Invoke("ContainerMenu", "_root.Menu_mc.onExitMenuRectClick")
    Utility.WaitMenuMode(0.2)
    if UI.IsMenuOpen("ContainerMenu")
        ; a replaced menu may lack that; taking the menu control away closes it as well
        Game.DisablePlayerControls(false, false, false, false, false, true, false)
        Utility.WaitMenuMode(0.2)
        Game.EnablePlayerControls(false, false, false, false, false, true, false, false)
    endIf
EndFunction

Function ReturnSatchel()
    ObjectReference bag = satchel
    if !bag
        return
    endIf
    satchel = None
    ; keep ownership, so studying a stolen item does not launder it; include quest items
    bag.RemoveAllItems(PlayerRef, true, true)
    bag.Delete()
EndFunction

Function PassTime(int a_hours)
    Game.DisablePlayerControls()
    ; The game's own screen fader. The fade-to-black image effects showed nothing on a modded renderer.
    Game.FadeOutGame(true, true, 0.0, 1.0)      ; to black
    Utility.Wait(0.9)
    Game.FadeOutGame(false, true, 2.0, 1.0)     ; hold black, then come back
    GameHour.Mod(a_hours)
    Utility.Wait(3.0)
    Game.EnablePlayerControls()
EndFunction

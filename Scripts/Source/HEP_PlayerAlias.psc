Scriptname HEP_PlayerAlias extends Quest
{Bench study. Despite the name this is the script on HEP_MasteryQuest; HEP_LoadAlias is the player alias.}

FormList Property HEP_TrackedItems Auto
FormList Property HEP_MasteryPerks Auto
FormList Property HEP_ProgressGlobals Auto
FormList Property HEP_ThresholdGlobals Auto
Actor Property PlayerRef Auto

Event OnInit()
    Register()
EndEvent

; SKSE drops menu registrations on every game load, so HEP_LoadAlias calls this again.
Function Register()
    RegisterForMenu("Crafting Menu")
EndFunction

; DESIGN NOTE: walk what the player carries and look each item up, instead of walking every tracked item (thousands
; on a large load order) and asking the inventory about each one.
Event OnMenuOpen(string menuName)
    if menuName != "Crafting Menu"
        return
    endIf

    float smithingSkill = PlayerRef.GetActorValue("Smithing")
    float skillMult = Math.Sqrt(smithingSkill / 20.0)
    if skillMult < 0.5
        skillMult = 0.5
    endIf

    ; Collect the matches first: crafting changes the inventory while this runs, which can make the same item turn up
    ; twice. Entries hold index + 1, because an empty slot is 0.
    int[] found = new int[128]
    int count = 0
    int k = PlayerRef.GetNumItems()
    while k > 0
        k -= 1
        Form carried = PlayerRef.GetNthForm(k)
        if carried
            int i = HEP_TrackedItems.Find(carried)
            if i >= 0 && found.Find(i + 1) < 0
                if count < 128
                    found[count] = i + 1
                    count += 1
                else
                    Study(i, skillMult)
                endIf
            endIf
        endIf
    endWhile

    int j = 0
    while j < count
        Study(found[j] - 1, skillMult)
        j += 1
    endWhile
EndEvent

Function Study(int i, float skillMult)
    Form trackedItem = HEP_TrackedItems.GetAt(i)
    if PlayerRef.GetItemCount(trackedItem) <= 0
        return
    endIf
    Perk masteryPerk = HEP_MasteryPerks.GetAt(i) as Perk
    if PlayerRef.HasPerk(masteryPerk)
        return
    endIf
    GlobalVariable progressGlobal = HEP_ProgressGlobals.GetAt(i) as GlobalVariable
    GlobalVariable thresholdGlobal = HEP_ThresholdGlobals.GetAt(i) as GlobalVariable
    float threshold = thresholdGlobal.GetValue()
    float oldProgress = progressGlobal.GetValue()
    float newProgress = oldProgress + skillMult
    progressGlobal.SetValue(newProgress)
    if newProgress >= threshold
        PlayerRef.AddPerk(masteryPerk)
        Debug.Notification("Mastered tempering: " + trackedItem.GetName())
    else
        int oldPct = (oldProgress / threshold * 100.0) as int
        int newPct = (newProgress / threshold * 100.0) as int
        if newPct >= 75 && oldPct < 75
            Debug.Notification(trackedItem.GetName() + " tempering study: 75%")
        elseif newPct >= 50 && oldPct < 50
            Debug.Notification(trackedItem.GetName() + " tempering study: 50%")
        elseif newPct >= 25 && oldPct < 25
            Debug.Notification(trackedItem.GetName() + " tempering study: 25%")
        endIf
    endIf
EndFunction

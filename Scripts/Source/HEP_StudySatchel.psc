Scriptname HEP_StudySatchel extends ObjectReference
{The study satchel takes one thing at a time; anything more goes straight back.}

Event OnItemAdded(Form akBaseItem, int aiItemCount, ObjectReference akItemReference, ObjectReference akSourceContainer)
    if !akSourceContainer
        return
    endIf
    int extra = 0
    if GetNumItems() > 1
        extra = GetItemCount(akBaseItem)        ; something else is already inside
    else
        extra = GetItemCount(akBaseItem) - 1    ; a whole stack was put in
    endIf
    if extra > 0
        RemoveItem(akBaseItem, extra, true, akSourceContainer)
        Debug.Notification("The satchel holds one item at a time.")
    endIf
EndEvent

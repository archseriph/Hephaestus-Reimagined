Scriptname HEP_FolioPower extends ActiveMagicEffect
{Opens the Schematics Folio. HEP_MCM keeps the folio and fills it.}

Event OnEffectStart(Actor akTarget, Actor akCaster)
    Quest q = Quest.GetQuest("HEP_MCMQuest")
    HEP_MCM mcm = q as HEP_MCM
    if mcm
        mcm.OpenFolio()
    endIf
EndEvent

Scriptname HEP_LoadAlias extends ReferenceAlias
{On the player alias of the study quest (bench visits or timed). Only an alias or actor script is told that a save
was loaded.}

Event OnPlayerLoadGame()
    HEP_PlayerAlias bench = GetOwningQuest() as HEP_PlayerAlias
    if bench
        bench.Register()
    endIf
    HEP_Study timed = GetOwningQuest() as HEP_Study
    if timed
        timed.Setup()
    endIf
EndEvent

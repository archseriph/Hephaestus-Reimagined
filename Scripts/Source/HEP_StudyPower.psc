Scriptname HEP_StudyPower extends ActiveMagicEffect
{The Study Item power.}

HEP_Study Property StudyQuest Auto

Event OnEffectStart(Actor akTarget, Actor akCaster)
    StudyQuest.BeginStudy()
EndEvent

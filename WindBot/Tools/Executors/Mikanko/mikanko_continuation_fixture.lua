-- Test-only setup for the public decision fixtures. Real card scripts are unchanged.
function c99999990.initial_effect(c)
    local start=Effect.CreateEffect(c)
    start:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS)
    start:SetCode(EVENT_PHASE+PHASE_STANDBY)
    start:SetCountLimit(1)
    start:SetOperation(function(e)
        if Duel.GetTurnCount()~=1 then return end
        e:Reset()
        local function add(code,player,location,position)
            local card=Duel.GetFirstMatchingCard(Card.IsCode,player,LOCATION_DECK+LOCATION_EXTRA,0,nil,code)
            if not card then card=Duel.CreateToken(player,code) end
            Duel.MoveToField(card,player,player,location,position,true,1)
            return card
        end
        Duel.Remove(c,POS_FACEDOWN,REASON_RULE)
        if HARPIE_SCENARIO then
            add(63261835,0,LOCATION_MZONE,POS_FACEUP_ATTACK):CompleteProcedure()
            local augusta=Duel.GetFirstMatchingCard(Card.IsCode,0,LOCATION_EXTRA,0,nil,23965033)
            Duel.MoveToField(augusta,0,0,LOCATION_MZONE,POS_FACEUP_ATTACK,true,2)
            augusta:CompleteProcedure()
        else
            add(60461804,0,LOCATION_MZONE,POS_FACEUP_ATTACK):CompleteProcedure()
            add(24094653,0,LOCATION_SZONE,POS_FACEDOWN)
            Duel.SetLP(0,4000)
        end
    end)
    Duel.RegisterEffect(start,0)
    local finish=Effect.CreateEffect(c)
    finish:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS)
    finish:SetCode(EVENT_PHASE+PHASE_END)
    finish:SetCountLimit(1)
    finish:SetOperation(function()
        if Duel.GetTurnCount()>=2 then Duel.Win(1,0x55) end
    end)
    Duel.RegisterEffect(finish,0)
    local clear=Effect.CreateEffect(c)
    clear:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS)
    clear:SetCode(EVENT_PHASE+PHASE_STANDBY)
    clear:SetCountLimit(1)
    clear:SetOperation(function(e)
        if Duel.GetTurnCount()~=2 then return end
        e:Reset()
        if not HARPIE_SCENARIO then
            local spent=Duel.GetMatchingGroup(Card.IsCode,0,0,LOCATION_HAND,nil,14532163,27204311)
            Duel.SendtoGrave(spent,REASON_RULE)
        end
    end)
    Duel.RegisterEffect(clear,0)
    -- Hold DPE through the setup and Standby. It becomes legal at Main1.
    local gate=Effect.CreateEffect(c)
    gate:SetType(EFFECT_TYPE_FIELD)
    gate:SetCode(EFFECT_CANNOT_ACTIVATE)
    gate:SetProperty(EFFECT_FLAG_PLAYER_TARGET)
    gate:SetTargetRange(1,0)
    gate:SetValue(function()
        local phase=Duel.GetCurrentPhase()
        return Duel.GetTurnCount()==1 or phase==PHASE_DRAW or phase==PHASE_STANDBY
    end)
    gate:SetReset(RESET_PHASE+PHASE_END,2)
    Duel.RegisterEffect(gate,0)
end

-- Test-only board constructor. Never installed in MDPro4 or shipped to a duel.
-- The runner substitutes CASE_ID and adds this separate card to an isolated CDB.
-- Existing card scripts remain byte-identical. Only initial state and fixture
-- termination are artificial; responses, costs, targets and resolution are OCG.
local s,id=GetID()
local case_id=CASE_ID
function s.initial_effect(c)
    local tp=0 -- runner fixes the tested bot as first player
    local e=Effect.CreateEffect(c)
    e:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS)
    e:SetCode(EVENT_PHASE+PHASE_STANDBY)
    e:SetCountLimit(1)
    e:SetOperation(function(e)
        if Duel.GetTurnCount()~=((case_id==5 or (case_id>=7 and case_id<=20)) and 3 or 1) then return end
        e:Reset()
        Duel.Remove(Duel.GetFieldGroup(tp,LOCATION_HAND,LOCATION_HAND),POS_FACEDOWN,REASON_RULE)
        local function card(code,p,loc,seq)
            local g=Duel.GetMatchingGroup(Card.IsCode,p,LOCATION_DECK+LOCATION_EXTRA,0,nil,code)
            local tc=g:GetFirst()
            if not tc then tc=Duel.CreateToken(p,code) end
            if loc==LOCATION_MZONE or loc==LOCATION_SZONE then
                local pos=(loc==LOCATION_MZONE or code==21011044) and POS_FACEUP_ATTACK or POS_FACEDOWN
                if code==97518132 then pos=POS_FACEUP_DEFENSE end
                Duel.MoveToField(tc,p,p,loc,pos,true,1<<seq)
                if loc==LOCATION_MZONE then tc:CompleteProcedure() end
            elseif loc==LOCATION_GRAVE then Duel.SendtoGrave(tc,REASON_RULE)
            else Duel.SendtoHand(tc,p,REASON_RULE) end
            return tc
        end
        if case_id==21 or case_id==22 then
            -- The other two spell zones have already been committed. The
            -- tested bot decides whether to set Power. Construct the later
            -- attack window without scripting either player's response.
            local a=card(10045474,tp,LOCATION_SZONE,1)
            local b=card(98338153,tp,LOCATION_SZONE,2)
            card(71599346,tp,LOCATION_HAND,0)
            local late=Effect.CreateEffect(c)
            late:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS)
            late:SetCode(EVENT_PHASE_START+PHASE_MAIN1)
            late:SetOperation(function(le)
                if Duel.GetTurnCount()~=2 then return end
                le:Reset()
                Duel.SendtoGrave(a,REASON_RULE)
                Duel.SendtoGrave(b,REASON_RULE)
                card(89631139,1-tp,LOCATION_MZONE,1)
                if case_id==22 then card(23434538,tp,LOCATION_MZONE,2) end
                Duel.SetLP(tp,5700)
            end)
            Duel.RegisterEffect(late,tp)
        elseif case_id==1 then
            card(51227866,tp,LOCATION_SZONE,0)
            card(98338152,tp,LOCATION_SZONE,1)
            card(98829635,tp,LOCATION_SZONE,2)
            card(55623480,1-tp,LOCATION_GRAVE,0)
            card(18144506,1-tp,LOCATION_HAND,0)
        elseif case_id==2 or case_id==3 or case_id==6 then
            card(38817295,tp,LOCATION_SZONE,0)
            card(26077387,tp,LOCATION_MZONE,0)
            card(80280944,1-tp,LOCATION_MZONE,1)
            card(case_id==3 and 4779823 or 95503687,1-tp,LOCATION_MZONE,0)
            if case_id==2 then
                card(77558536,1-tp,LOCATION_GRAVE,0)
                card(89631139,1-tp,LOCATION_HAND,0)
            end
        elseif case_id==4 then
            card(26077387,tp,LOCATION_MZONE,0)
            card(37351133,tp,LOCATION_MZONE,1)
            card(70368879,tp,LOCATION_HAND,0)
            Duel.SetLP(1-tp,2500)
        elseif case_id==5 then
            card(89631139,tp,LOCATION_MZONE,0)
            card(41462083,1-tp,LOCATION_MZONE,0)
            card(34433770,tp,LOCATION_HAND,0)
            for _,code in ipairs({98338152,51227866,76072561,90673288}) do
                card(code,tp,LOCATION_GRAVE,0)
            end
            Duel.SetLP(1-tp,600)
        elseif case_id==16 or case_id==17 then
            -- Ensure a battle is available, then construct only the public
            -- post-battle board. All Link selections use the actual scripts.
            local attacker=card(case_id==16 and 63288573 or 89631139,tp,LOCATION_MZONE,case_id==16 and 5 or 1)
            local late=Effect.CreateEffect(c)
            late:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS)
            late:SetCode(EVENT_PHASE_START+PHASE_MAIN2)
            late:SetOperation(function(le)
                le:Reset()
                if case_id==16 then
                    card(37351133,tp,LOCATION_MZONE,2)
                    local tiras=card(31386180,1-tp,LOCATION_MZONE,1)
                    Duel.GetControl(tiras,tp,PHASE_END,1)
                else
                    Duel.SendtoGrave(attacker,REASON_RULE)
                    card(26077387,tp,LOCATION_MZONE,2)
                end
                card(63166095,tp,LOCATION_HAND,0)
            end)
            Duel.RegisterEffect(late,tp)
        elseif case_id==18 then
            card(37351133,tp,LOCATION_MZONE,1)
            for _,code in ipairs({98338152,51227866,34433770}) do
                card(code,tp,LOCATION_GRAVE,0)
            end
        elseif case_id==20 then
            card(90673288,tp,LOCATION_MZONE,5)
            card(2851070,1-tp,LOCATION_MZONE,1)
            for _,code in ipairs({98338152,51227866,34433770}) do
                card(code,tp,LOCATION_GRAVE,0)
            end
            Duel.SetLP(tp,1300)
        elseif case_id==19 then
            card(25072579,tp,LOCATION_MZONE,5)
            card(89631139,1-tp,LOCATION_MZONE,1)
        elseif case_id==14 then
            card(55410871,1-tp,LOCATION_MZONE,2)
            card(34433770,tp,LOCATION_HAND,0)
            for _,code in ipairs({98338152,51227866,76072561,90673288}) do
                card(code,tp,LOCATION_GRAVE,0)
            end
        elseif case_id==15 then
            card(76072561,tp,LOCATION_MZONE,5)
            card(18144506,1-tp,LOCATION_SZONE,2)
        elseif case_id==13 then
            card(94977269,1-tp,LOCATION_MZONE,2)
            card(30271097,tp,LOCATION_HAND,0)
        elseif case_id==11 or case_id==12 then
            -- Public turn-three board inspired by Daru vs Shaddoll-v14.
            -- Substitute Fallen for Enemy Controller and retain the real Lua.
            card(94977269,1-tp,LOCATION_MZONE,2)
            card(97518132,1-tp,LOCATION_MZONE,3)
            card(21011044,1-tp,LOCATION_SZONE,2)
            for _,code in ipairs({26077389,9726841,34433770,30271097}) do
                card(code,tp,LOCATION_HAND,0)
            end
            if case_id==11 then card(63166095,tp,LOCATION_GRAVE,0) end
            for _,code in ipairs({63166095,9726841,75147529,90673289,76072561,
                37351134,70368879,70368879,71599346,20508881,20508881,32807848}) do
                card(code,tp,LOCATION_GRAVE,0)
            end
            Duel.SetLP(1-tp,9200)
        elseif case_id==7 or case_id==9 then
            card(89631139,tp,LOCATION_MZONE,0)
            card(89631139,1-tp,LOCATION_MZONE,0)
            card(71599346,tp,LOCATION_HAND,0)
            Duel.SetLP(1-tp,case_id==7 and 3000 or 8000)
        elseif case_id==8 or case_id==10 then
            card(26077389,tp,LOCATION_MZONE,0)
            card(98338153,tp,LOCATION_GRAVE,0)
            card(9726841,tp,LOCATION_HAND,0)
            if case_id==8 then
                card(71599346,tp,LOCATION_HAND,0)
            else
                -- Force the late decision window only. The four Attributes
                -- must still be earned through actual card activations.
                card(9726841,tp,LOCATION_HAND,0)
                local late=Effect.CreateEffect(c)
                late:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS)
                late:SetCode(EVENT_PHASE_START+PHASE_MAIN2)
                late:SetOperation(function(le)
                    le:Reset()
                    card(71599346,tp,LOCATION_HAND,0)
                    card(95503687,1-tp,LOCATION_MZONE,0)
                    card(77558536,1-tp,LOCATION_MZONE,1)
                end)
                Duel.RegisterEffect(late,tp)
            end
            Duel.SetLP(1-tp,20000)
        end
        -- Let the set Quick-Play cards age for a turn. No strategic decision by
        -- the tested bot is simulated; it receives actual turn-two chain offers.
        local skips=(case_id==5 or case_id>=7) and {} or {EFFECT_SKIP_M1,EFFECT_SKIP_BP,EFFECT_SKIP_M2}
        for _,code in ipairs(skips) do
            local skip=Effect.CreateEffect(c)
            skip:SetType(EFFECT_TYPE_FIELD)
            skip:SetProperty(EFFECT_FLAG_PLAYER_TARGET)
            skip:SetCode(code)
            skip:SetTargetRange(1,0)
            skip:SetReset(RESET_PHASE+PHASE_END)
            Duel.RegisterEffect(skip,tp)
        end
    end)
    Duel.RegisterEffect(e,tp)
    local finish=Effect.CreateEffect(c)
    finish:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS)
    finish:SetCode(EVENT_PHASE+PHASE_END)
    finish:SetCountLimit(1)
    finish:SetOperation(function()
        local final_turn=(case_id>=7 and case_id<=20) and 4 or ((case_id==4 or case_id==5) and 3 or 2)
        if Duel.GetTurnCount()<final_turn then return end
        if case_id==10 then
            local a=Duel.GetFieldCard(1-tp,LOCATION_MZONE,0)
            local b=Duel.GetFieldCard(1-tp,LOCATION_MZONE,1)
            if not (a and b and a:IsDisabled() and b:IsDisabled()
                and Duel.GetFieldGroupCount(tp,LOCATION_MZONE,0)>0) then
                Duel.Win(1-tp,0x55)
                return
            end
        end
        Duel.Win(tp,0x55)
    end)
    Duel.RegisterEffect(finish,tp)
end

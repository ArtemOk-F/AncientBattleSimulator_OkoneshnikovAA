using System;
using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;

public class BlueAgent : Agent
{
    public enum AgentProfile { Aggressive, Careful, Formation, Phalanx }

    [Header("Scene References")]
    public Unit blueUnit;
    [Tooltip("Противники агента. Принимает любой Unit (как EnemyAI с алгоритмическим поведением, так и Warrior с другим BlueAgent для phalanx-сцен).")]
    public Unit[] enemies;

    [Tooltip("Союзники по фаланге. Используется только профилем Phalanx для наблюдений и наград за поддержание строя.")]
    public Unit[] allies;

    [Header("Spawn Points")]
    public Transform[] agentSpawnPoints;
    public Transform[] enemySpawnPoints;

    [Header("Spawn Randomization")]
    public bool randomizeSpawns = true;
    public float positionJitter = 0.3f;
    public float rotationJitter = 20f;

    [Header("Profile")]
    public AgentProfile profile = AgentProfile.Aggressive;

    [Header("Observation Settings")]
    public int observedEnemyCount = 3;
    [Tooltip("Сколько ближайших живых союзников попадают в фиксированный вектор наблюдений (только Phalanx профиль).")]
    public int observedAllyCount = 5;

    [Header("Formation Settings")]
    public Unit rightNeighbor;
    public Transform finishLine;
    public float desiredNeighborDistance = 1.5f;
    public MarchingBot anchorBot;
    public bool forceForwardMove = false;

    [Header("Phalanx Mode")]
    [Tooltip("Если включено, смерть агента не завершает эпизод. Сброс контролируется внешним PhalanxArena.")]
    public bool phalanxMode = false;
    [Tooltip("Только для профиля Phalanx. Если включено - используются осторожные награды (выживание, блок) вместо агрессивных. " +
             "Наблюдения и поведение те же (92 float), отличается только таблица наград. Behavior Name надо ставить отдельный (BlueAgentPhalanxCareful).")]
    public bool carefulPhalanx = false;
    private bool reachedFinishThisEpisode;

    private RewardConfig rw;
    private StatsRecorder statsRecorder;

    private int statWins;
    private int statKills;
    private int statDamageReceived;
    private int statBlocks;
    private int statTotalAttacks;
    private int statSuccessfulHits;
    private int statEnemyBlocks;

    private float lastForwardX;

    [Serializable]
    public struct RewardConfig
    {
        public float approachReward;
        public float retreatPenalty; 
        public float crowdPenalty;
        public float closeApproachPenalty;
        public float attackAimedBonus;
        public float attackUnaimedPenalty;
        public float backTurnedPenalty;
        public float orientationBonus;
        public float orientationAwayPenalty;
        public float timeCost;
        public float stayAliveBonus;

        public float killBonus;
        public float damageReceivedPenalty;
        public float deathPenalty;
        public float hitEnemyBonus;
        public float blockedAttackBonus;
        public float ourAttackBlockedPenalty;

        public float forwardProgressMul;
        public float backwardProgressMul;
        public float formationBandReward;
        public float formationBandWidth;
        public float neighborDistancePenaltyMul;
        public float neighborLostPenalty;
        public float facingForwardBonus;
        public float reachFinishBonus;
        public float idlePenalty;

        public float allyCollisionPenalty;
        public float allyCollisionDistance;
    }

    private static RewardConfig MakeAggressive() => new RewardConfig
    {
        approachReward = +0.015f,
        retreatPenalty = -0.03f,
        crowdPenalty = -0.01f,
        closeApproachPenalty = 0f,
        attackAimedBonus = +0.03f,
        attackUnaimedPenalty = -0.02f,
        backTurnedPenalty = -0.07f,
        orientationBonus = +0.005f,
        orientationAwayPenalty = -0.006f,
        timeCost = -0.001f,
        stayAliveBonus = 0f,
        killBonus = +0.75f,
        damageReceivedPenalty = -0.35f,
        deathPenalty = -1f,
        hitEnemyBonus = +0.15f,
        blockedAttackBonus = +0.05f,
        ourAttackBlockedPenalty = -0.01f,
    };

    private static RewardConfig MakeCareful() => new RewardConfig
    {
        approachReward = 0f,
        retreatPenalty = 0f,
        crowdPenalty = 0f,
        closeApproachPenalty = -0.01f,
        attackAimedBonus = +0.005f,
        attackUnaimedPenalty = -0.01f,
        backTurnedPenalty = -0.03f,
        orientationBonus = 0f,
        orientationAwayPenalty = 0f,
        timeCost = -0.001f,
        stayAliveBonus = +0.002f,
        killBonus = +0.6f,
        damageReceivedPenalty = -0.5f,
        deathPenalty = -1f,
        hitEnemyBonus = +0.08f,
        blockedAttackBonus = +0.2f,
        ourAttackBlockedPenalty = -0.01f,
    };

    private static RewardConfig MakeFormation() => new RewardConfig
    {
        approachReward = 0f, retreatPenalty = 0f, crowdPenalty = 0f, closeApproachPenalty = 0f,
        attackAimedBonus = 0f, attackUnaimedPenalty = 0f, backTurnedPenalty = 0f,
        orientationBonus = 0f, orientationAwayPenalty = 0f,
        killBonus = 0f, damageReceivedPenalty = 0f, deathPenalty = 0f,
        hitEnemyBonus = 0f, blockedAttackBonus = 0f, ourAttackBlockedPenalty = 0f,

        timeCost = -0.0005f,
        stayAliveBonus = 0f,

        forwardProgressMul = +0.3f,
        backwardProgressMul = -3.0f,
        formationBandReward = +0.5f,
        formationBandWidth = 1.0f,
        neighborDistancePenaltyMul = -0.02f,
        neighborLostPenalty = -0.05f,
        facingForwardBonus = +0.02f,
        reachFinishBonus = +2f,
        idlePenalty = -0.005f,
    };

    private static RewardConfig MakePhalanx() => new RewardConfig
    {
        approachReward = +0.015f,
        retreatPenalty = -0.03f,
        crowdPenalty = -0.01f,
        closeApproachPenalty = 0f,
        attackAimedBonus = +0.03f,
        attackUnaimedPenalty = -0.02f,
        backTurnedPenalty = -0.07f,
        orientationBonus = +0.005f,
        orientationAwayPenalty = -0.006f,
        timeCost = -0.001f,
        stayAliveBonus = 0f,
        killBonus = +0.75f,
        damageReceivedPenalty = -0.35f,
        deathPenalty = -1f,
        hitEnemyBonus = +0.15f,
        blockedAttackBonus = +0.05f,
        ourAttackBlockedPenalty = -0.01f,

        forwardProgressMul = 0f, backwardProgressMul = 0f,
        formationBandReward = 0f, formationBandWidth = 1f,
        neighborDistancePenaltyMul = 0f, neighborLostPenalty = 0f,
        facingForwardBonus = 0f, reachFinishBonus = 0f, idlePenalty = 0f,

        allyCollisionPenalty = -0.03f,
        allyCollisionDistance = 0.8f,
    };

    private static RewardConfig MakePhalanxCareful() => new RewardConfig
    {
        approachReward = 0f,
        retreatPenalty = 0f,
        crowdPenalty = 0f,
        closeApproachPenalty = -0.01f,
        attackAimedBonus = +0.005f,
        attackUnaimedPenalty = -0.01f,
        backTurnedPenalty = -0.03f,
        orientationBonus = 0f,
        orientationAwayPenalty = 0f,
        timeCost = -0.001f,
        stayAliveBonus = +0.002f,
        killBonus = +0.6f,
        damageReceivedPenalty = -0.5f,
        deathPenalty = -1f,
        hitEnemyBonus = +0.08f,
        blockedAttackBonus = +0.2f,
        ourAttackBlockedPenalty = -0.01f,

        forwardProgressMul = 0f, backwardProgressMul = 0f,
        formationBandReward = 0f, formationBandWidth = 1f,
        neighborDistancePenaltyMul = 0f, neighborLostPenalty = 0f,
        facingForwardBonus = 0f, reachFinishBonus = 0f, idlePenalty = 0f,

        allyCollisionPenalty = -0.03f,
        allyCollisionDistance = 0.8f,
    };

    public override void Initialize()
    {
        switch (profile)
        {
            case AgentProfile.Aggressive: rw = MakeAggressive(); break;
            case AgentProfile.Careful:    rw = MakeCareful();    break;
            case AgentProfile.Formation:  rw = MakeFormation();  break;
            case AgentProfile.Phalanx:    rw = carefulPhalanx ? MakePhalanxCareful() : MakePhalanx(); break;
        }
        statsRecorder = Academy.Instance.StatsRecorder;

        if (enemies != null)
        {
            foreach (var e in enemies)
            {
                if (e is EnemyAI ai) ai.target = blueUnit.transform;
            }
        }

        if (profile == AgentProfile.Formation && anchorBot != null)
        {
            anchorBot.OnReachedFinish += HandleAnchorFinished;
        }
    }

    void OnDestroy()
    {
        if (anchorBot != null) anchorBot.OnReachedFinish -= HandleAnchorFinished;
    }

    private void HandleAnchorFinished()
    {
        EndEpisode();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        blueUnit.health.OnDamageTaken += HandleTakeDamage;
        blueUnit.health.OnDeath += HandleDeath;
        blueUnit.OnAttackBlocked += HandleBlock;
        if (enemies != null)
        {
            foreach (var e in enemies)
            {
                if (e == null) continue;
                e.health.OnDeath += HandleEnemyKilled;
                e.health.OnDamageTaken += HandleEnemyHit;
                e.OnAttackBlocked += HandleBlockEnemy;
            }
        }
    }

    protected override void OnDisable()
    {
        blueUnit.health.OnDamageTaken -= HandleTakeDamage;
        blueUnit.health.OnDeath -= HandleDeath;
        blueUnit.OnAttackBlocked -= HandleBlock;
        if (enemies != null)
        {
            foreach (var e in enemies)
            {
                if (e == null) continue;
                e.health.OnDeath -= HandleEnemyKilled;
                e.health.OnDamageTaken -= HandleEnemyHit;
                e.OnAttackBlocked -= HandleBlockEnemy;
            }
        }
        base.OnDisable();
    }

    public override void OnEpisodeBegin()
    {
        if (statsRecorder != null)
        {
            string p = ProfileShortName();
            if (profile == AgentProfile.Formation)
            {
                statsRecorder.Add($"CustomStats/{p}_FinishX", blueUnit.transform.position.x, StatAggregationMethod.Average);
            }
            else
            {
                statsRecorder.Add($"CustomStats/{p}_1_Wins", statWins, StatAggregationMethod.Average);
                statsRecorder.Add($"CustomStats/{p}_2_Kills_Per_Run", statKills, StatAggregationMethod.Average);
                statsRecorder.Add($"CustomStats/{p}_3_Damage_Received", statDamageReceived, StatAggregationMethod.Average);
                statsRecorder.Add($"CustomStats/{p}_4_Attacks_Blocked", statBlocks, StatAggregationMethod.Average);
                statsRecorder.Add($"CustomStats/{p}_5_Total_Attacks", statTotalAttacks, StatAggregationMethod.Average);
                statsRecorder.Add($"CustomStats/{p}_6_Successful_Hits", statSuccessfulHits, StatAggregationMethod.Average);
                statsRecorder.Add($"CustomStats/{p}_7_Hits_On_Enemy_Shield", statEnemyBlocks, StatAggregationMethod.Average);
            }
        }

        statWins = 0;
        statKills = 0;
        statDamageReceived = 0;
        statBlocks = 0;
        statTotalAttacks = 0;
        statSuccessfulHits = 0;
        statEnemyBlocks = 0;

        if (phalanxMode)
        {
            blueUnit.ResetUnit();
            blueUnit.health.ResetHealth();
            lastForwardX = blueUnit.transform.position.x;
            reachedFinishThisEpisode = false;
            return;
        }

        Transform agentSpawn = PickAgentSpawn();
        PlaceUnit(blueUnit.transform, agentSpawn);
        blueUnit.ResetUnit();
        blueUnit.health.ResetHealth();
        lastForwardX = blueUnit.transform.position.x;
        reachedFinishThisEpisode = false;

        if (profile != AgentProfile.Formation && enemies != null && enemies.Length > 0)
        {
            var pool = new System.Collections.Generic.List<Transform>(enemySpawnPoints);
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e == null) continue;
                Transform spawn = PickEnemySpawn(pool, i);
                if (spawn != null) PlaceUnit(e.transform, spawn);
                e.ResetUnit();
                e.health.ResetHealth();
            }
        }
    }

    private string ProfileShortName()
    {
        switch (profile)
        {
            case AgentProfile.Aggressive: return "Aggr";
            case AgentProfile.Careful:    return "Care";
            case AgentProfile.Formation:  return "Form";
            case AgentProfile.Phalanx:    return carefulPhalanx ? "PhxC" : "Phx";
            default: return "Unk";
        }
    }

    private Transform PickAgentSpawn()
    {
        if (agentSpawnPoints == null || agentSpawnPoints.Length == 0) return null;
        if (randomizeSpawns)
            return agentSpawnPoints[UnityEngine.Random.Range(0, agentSpawnPoints.Length)];
        return agentSpawnPoints[0];
    }

    private Transform PickEnemySpawn(System.Collections.Generic.List<Transform> pool, int fallbackIndex)
    {
        if (enemySpawnPoints == null || enemySpawnPoints.Length == 0) return null;

        if (randomizeSpawns && pool.Count > 0)
        {
            int idx = UnityEngine.Random.Range(0, pool.Count);
            var spawn = pool[idx];
            pool.RemoveAt(idx);
            return spawn;
        }
        return enemySpawnPoints[fallbackIndex % enemySpawnPoints.Length];
    }

    private void PlaceUnit(Transform t, Transform spawn)
    {
        if (spawn == null) return;
        Vector3 pos = spawn.position;
        Quaternion rot = spawn.rotation;
        if (randomizeSpawns)
        {
            Vector2 jit = UnityEngine.Random.insideUnitCircle * positionJitter;
            pos += new Vector3(jit.x, jit.y, 0);
            rot *= Quaternion.Euler(0, 0, UnityEngine.Random.Range(-rotationJitter, rotationJitter));
        }
        t.SetPositionAndRotation(pos, rot);
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        switch (profile)
        {
            case AgentProfile.Formation:
                CollectFormationObservations(sensor);
                break;
            case AgentProfile.Phalanx:
                CollectPhalanxObservations(sensor);
                break;
            default:
                CollectCombatObservations(sensor);
                break;
        }
    }

    private void CollectCombatObservations(VectorSensor sensor)
    {
        sensor.AddObservation(blueUnit.transform.position);
        sensor.AddObservation(blueUnit.transform.up);
        sensor.AddObservation(blueUnit.isExhausted ? 1f : 0f);
        sensor.AddObservation(blueUnit.currentStamina / blueUnit.maxStamina);
        sensor.AddObservation((float)blueUnit.health.Current / blueUnit.health.Max);
        sensor.AddObservation(blueUnit.shield != null ? blueUnit.shield.GetShieldPosition() / 2f : 0f);

        var sorted = GetTopKNearest(observedEnemyCount);
        for (int i = 0; i < observedEnemyCount; i++)
        {
            var e = i < sorted.Count ? sorted[i] : null;
            if (e != null && !e.health.IsDead)
            {
                Vector3 toEnemy = e.transform.position - blueUnit.transform.position;
                float dist = toEnemy.magnitude;
                Vector2 dir = toEnemy / Mathf.Max(dist, 0.0001f);
                float dot = Vector2.Dot(blueUnit.transform.up, dir);

                sensor.AddObservation(toEnemy);
                sensor.AddObservation(e.transform.up);
                sensor.AddObservation((float)e.health.Current / e.health.Max);
                sensor.AddObservation(dot);
                sensor.AddObservation(Mathf.Clamp01(dist / 10f));
                sensor.AddObservation(1f);
            }
            else
            {
                sensor.AddObservation(Vector3.zero);
                sensor.AddObservation(Vector3.zero);
                sensor.AddObservation(0f);
                sensor.AddObservation(0f);
                sensor.AddObservation(0f);
                sensor.AddObservation(0f);
            }
        }

        int aliveCount = CountAlive();
        int totalEnemies = enemies != null ? enemies.Length : 0;
        sensor.AddObservation(totalEnemies > 0 ? (float)aliveCount / totalEnemies : 0f);
    }

    private void CollectPhalanxObservations(VectorSensor sensor)
    {
        CollectCombatObservations(sensor);

        var sortedAllies = GetTopKNearestAllies(observedAllyCount);
        for (int i = 0; i < observedAllyCount; i++)
        {
            var a = i < sortedAllies.Count ? sortedAllies[i] : null;
            if (a != null && a.health != null && !a.health.IsDead)
            {
                Vector3 toAlly = a.transform.position - blueUnit.transform.position;
                float dist = toAlly.magnitude;
                Vector2 dir = toAlly / Mathf.Max(dist, 0.0001f);
                float dot = Vector2.Dot(blueUnit.transform.up, dir);

                sensor.AddObservation(toAlly);
                sensor.AddObservation(a.transform.up);
                sensor.AddObservation((float)a.health.Current / a.health.Max);
                sensor.AddObservation(dot);
                sensor.AddObservation(Mathf.Clamp01(dist / 10f));
                sensor.AddObservation(1f);
            }
            else
            {
                sensor.AddObservation(Vector3.zero);
                sensor.AddObservation(Vector3.zero);
                sensor.AddObservation(0f);
                sensor.AddObservation(0f);
                sensor.AddObservation(0f);
                sensor.AddObservation(0f);
            }
        }

        int totalAllies = allies != null ? allies.Length : 0;
        int aliveAllies = CountAliveAllies();
        sensor.AddObservation(totalAllies > 0 ? (float)aliveAllies / totalAllies : 0f);
    }

    private void CollectFormationObservations(VectorSensor sensor)
    {
        sensor.AddObservation(blueUnit.transform.position);
        sensor.AddObservation(blueUnit.transform.up);
        sensor.AddObservation(blueUnit.isExhausted ? 1f : 0f);
        sensor.AddObservation(blueUnit.currentStamina / blueUnit.maxStamina);

        bool hasNeighbor = rightNeighbor != null;
        sensor.AddObservation(hasNeighbor ? 1f : 0f);
        if (hasNeighbor)
        {
            Vector3 toNeighbor = rightNeighbor.transform.position - blueUnit.transform.position;
            sensor.AddObservation(toNeighbor);
            sensor.AddObservation(rightNeighbor.transform.up);
            float distError = toNeighbor.magnitude - desiredNeighborDistance;
            sensor.AddObservation(distError);
        }
        else
        {
            sensor.AddObservation(Vector3.zero);
            sensor.AddObservation(Vector3.zero);
            sensor.AddObservation(0f);
        }

        float distToFinish = finishLine != null
            ? finishLine.position.x - blueUnit.transform.position.x
            : 0f;
        sensor.AddObservation(distToFinish);
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        if (profile == AgentProfile.Formation)
        {
            OnFormationAction(actions);
            return;
        }
        OnCombatAction(actions);
    }

    private void OnCombatAction(ActionBuffers actions)
    {
        float move = Mathf.Clamp(actions.ContinuousActions[0], -1f, 1f);
        float turn = Mathf.Clamp(actions.ContinuousActions[1], -1f, 1f);
        bool sprint = actions.ContinuousActions.Length > 2 && actions.ContinuousActions[2] > 0.5f;
        int attackType = actions.DiscreteActions[0];
        int shieldPos = actions.DiscreteActions[1];

        Unit closestAliveEnemy = GetClosestAliveEnemy(out float minDist);
        Vector2 forward = blueUnit.transform.up;

        blueUnit.Move(forward * move, sprint);
        blueUnit.Rotate(turn);

        if (closestAliveEnemy != null)
        {
            Vector2 toEnemy = ((Vector2)closestAliveEnemy.transform.position - (Vector2)blueUnit.transform.position).normalized;
            float moveDir = Vector2.Dot(forward, toEnemy);

            if (profile == AgentProfile.Aggressive)
            {
                if (move > 0.1f && moveDir > 0.7f) AddReward(rw.approachReward);
                if (move < -0.1f && moveDir > 0.7f) AddReward(rw.retreatPenalty);
                if (minDist < 2.5f && moveDir < 0.4f) AddReward(rw.crowdPenalty);
            }
            else
            {
                if (move > 0.1f && minDist < 1.5f && moveDir > 0.6f) AddReward(rw.closeApproachPenalty);
            }
        }

        if (attackType < 3)
        {
            blueUnit.Attack(attackType);
            statTotalAttacks++;

            if (closestAliveEnemy != null && minDist < 2.5f)
            {
                Vector2 toEnemy = ((Vector2)closestAliveEnemy.transform.position - (Vector2)blueUnit.transform.position).normalized;
                float dot = Vector2.Dot(blueUnit.transform.up, toEnemy);
                if (dot > 0.8f) AddReward(rw.attackAimedBonus);
                else if (dot < 0.4f) AddReward(rw.attackUnaimedPenalty);
            }
        }

        if (blueUnit.shield != null)
            blueUnit.shield.SetShieldPosition(shieldPos);

        float minDistAny = float.MaxValue;
        float minDot = 1f;
        foreach (var e in enemies)
        {
            if (e.health.IsDead) continue;
            float dist = Vector2.Distance(blueUnit.transform.position, e.transform.position);
            if (dist < minDistAny)
            {
                minDistAny = dist;
                Vector2 dirToEnemy = (e.transform.position - blueUnit.transform.position).normalized;
                minDot = Vector2.Dot(blueUnit.transform.up, dirToEnemy);
            }
        }
        if (minDistAny < 3f && minDot < 0.3f)
            AddReward(rw.backTurnedPenalty * (0.3f - minDot));

        if (closestAliveEnemy != null)
        {
            Vector2 toEnemy = ((Vector2)closestAliveEnemy.transform.position - (Vector2)blueUnit.transform.position).normalized;
            float dot = Vector2.Dot(blueUnit.transform.up, toEnemy);
            if (minDist < 3.5f)
            {
                AddReward(rw.orientationBonus * Mathf.Max(0f, dot));
                if (dot < 0f)
                    AddReward(rw.orientationAwayPenalty * Mathf.Abs(dot));
            }
        }

        AddReward(rw.timeCost);
        AddReward(rw.stayAliveBonus);

        if (profile == AgentProfile.Phalanx && allies != null && rw.allyCollisionDistance > 0f)
        {
            foreach (var a in allies)
            {
                if (a == null || a.health == null || a.health.IsDead) continue;
                float d = Vector2.Distance(blueUnit.transform.position, a.transform.position);
                if (d < rw.allyCollisionDistance)
                {
                    float closeness = 1f - d / rw.allyCollisionDistance;
                    AddReward(rw.allyCollisionPenalty * closeness);
                }
            }
        }
    }

    private void OnFormationAction(ActionBuffers actions)
    {
        float rawMove = Mathf.Clamp(actions.ContinuousActions[0], -1f, 1f);
        float turn = Mathf.Clamp(actions.ContinuousActions[1], -1f, 1f);
        bool sprint = actions.ContinuousActions.Length > 2 && actions.ContinuousActions[2] > 0.5f;
        Vector2 forward = blueUnit.transform.up;
        float moveSign;
        if (forceForwardMove)
            moveSign = 1f;
        else if (rawMove > 0.05f)
            moveSign = 1f;
        else if (rawMove < -0.05f)
            moveSign = -1f;
        else
            moveSign = 0f;

        Vector2 moveVec = forward * moveSign;
        if (moveVec.sqrMagnitude > 0.001f)
            moveVec = moveVec.normalized;

        blueUnit.Move(moveVec, sprint);
        blueUnit.Rotate(turn);

        float currentX = blueUnit.transform.position.x;
        float deltaX = currentX - lastForwardX;
        lastForwardX = currentX;
        if (deltaX > 0f)
            AddReward(rw.forwardProgressMul * deltaX);
        else
            AddReward(rw.backwardProgressMul * (-deltaX));
        if (rightNeighbor != null)
        {
            Vector2 myPos = blueUnit.transform.position;
            Vector2 nPos = rightNeighbor.transform.position;

            float xGap = nPos.x - myPos.x;
            float xError = Mathf.Abs(xGap - desiredNeighborDistance);
            float yError = Mathf.Abs(nPos.y - myPos.y);

            float closeness = Mathf.Max(0f, 1f - xError / rw.formationBandWidth);
            AddReward(rw.formationBandReward * closeness);

            if (yError > 0.5f)
                AddReward(rw.neighborDistancePenaltyMul * (yError - 0.5f));

            if (xError > desiredNeighborDistance * 2f)
                AddReward(rw.neighborLostPenalty);
        }
        AddReward(rw.facingForwardBonus * forward.x);

        if (Mathf.Abs(moveSign) < 0.1f)
            AddReward(rw.idlePenalty);

        if (!reachedFinishThisEpisode && finishLine != null && currentX >= finishLine.position.x)
        {
            AddReward(rw.reachFinishBonus);
            reachedFinishThisEpisode = true;
        }

        AddReward(rw.timeCost);
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var ca = actionsOut.ContinuousActions;
        ca[0] = Input.GetAxis("Vertical");
        ca[1] = Input.GetAxis("Horizontal");
        ca[2] = Input.GetKey(KeyCode.LeftShift) ? 1f : 0f;

        if (profile == AgentProfile.Formation) return;

        var da = actionsOut.DiscreteActions;
        da[0] = 3;
        if (Input.GetMouseButton(0)) da[0] = 1;
        if (Input.GetKey(KeyCode.E)) da[0] = 2;
        if (Input.GetKey(KeyCode.Q)) da[0] = 0;

        da[1] = 2;
        if (Input.GetKey(KeyCode.Alpha1)) da[1] = 0;
        if (Input.GetKey(KeyCode.Alpha2)) da[1] = 1;
    }

    private System.Collections.Generic.List<Unit> GetTopKNearest(int k)
    {
        var list = new System.Collections.Generic.List<Unit>(enemies.Length);
        foreach (var e in enemies)
            if (e != null && e.health != null && !e.health.IsDead) list.Add(e);

        Vector2 self = blueUnit.transform.position;
        list.Sort((a, b) =>
        {
            float da = ((Vector2)a.transform.position - self).sqrMagnitude;
            float db = ((Vector2)b.transform.position - self).sqrMagnitude;
            return da.CompareTo(db);
        });

        if (list.Count > k) list.RemoveRange(k, list.Count - k);
        return list;
    }

    private Unit GetClosestAliveEnemy(out float minDist)
    {
        minDist = float.MaxValue;
        Unit closest = null;
        foreach (var e in enemies)
        {
            if (e.health == null || e.health.IsDead) continue;
            float dist = Vector2.Distance(blueUnit.transform.position, e.transform.position);
            if (dist < minDist)
            {
                minDist = dist;
                closest = e;
            }
        }
        return closest;
    }

    private int CountAlive()
    {
        int n = 0;
        foreach (var e in enemies)
            if (e.health != null && !e.health.IsDead) n++;
        return n;
    }

    private System.Collections.Generic.List<Unit> GetTopKNearestAllies(int k)
    {
        var list = new System.Collections.Generic.List<Unit>(allies != null ? allies.Length : 0);
        if (allies == null) return list;

        foreach (var a in allies)
            if (a != null && a.health != null && !a.health.IsDead) list.Add(a);

        Vector2 self = blueUnit.transform.position;
        list.Sort((a, b) =>
        {
            float da = ((Vector2)a.transform.position - self).sqrMagnitude;
            float db = ((Vector2)b.transform.position - self).sqrMagnitude;
            return da.CompareTo(db);
        });

        if (list.Count > k) list.RemoveRange(k, list.Count - k);
        return list;
    }

    private int CountAliveAllies()
    {
        if (allies == null) return 0;
        int n = 0;
        foreach (var a in allies)
            if (a != null && a.health != null && !a.health.IsDead) n++;
        return n;
    }

    private void HandleEnemyKilled()
    {
        statKills++;
        AddReward(rw.killBonus);

        if (CountAlive() == 0)
        {
            statWins = 1;
            EndEpisode();
        }
    }

    private void HandleTakeDamage()
    {
        statDamageReceived++;
        AddReward(rw.damageReceivedPenalty);
    }

    private void HandleDeath()
    {
        AddReward(rw.deathPenalty);
        if (!phalanxMode) EndEpisode();
    }

    private void HandleEnemyHit()
    {
        statSuccessfulHits++;
        AddReward(rw.hitEnemyBonus);
    }

    private void HandleBlock()
    {
        statBlocks++;
        AddReward(rw.blockedAttackBonus);
    }

    private void HandleBlockEnemy()
    {
        statEnemyBlocks++;
        AddReward(rw.ourAttackBlockedPenalty);
    }
}

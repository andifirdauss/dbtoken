-- Atomically reserve, authorize, or update one scope. Example: a first-seen value adds both directions in one HSET.
local active, scope = KEYS[1], KEYS[2]
local op, id, owner, grant = ARGV[1], ARGV[2], ARGV[3], ARGV[4]
local version = tonumber(ARGV[14])
local current = tonumber(redis.call('GET', KEYS[3]) or 0)
if version < current then return {0, 'SCOPE_EXPIRED'} end
if version > current then redis.call('SET', KEYS[3], version) end
local clock = redis.call('TIME')
local now = tonumber(clock[1]) * 1000 + math.floor(tonumber(clock[2]) / 1000)
local idle, absolute = tonumber(ARGV[5]), tonumber(ARGV[6])
local ends
if op == 'create' then
    redis.call('ZREMRANGEBYSCORE', active, '-inf', now)
    if redis.call('ZCARD', active) >= tonumber(ARGV[7]) or redis.call('EXISTS', scope) == 1 then
        return {0, 'SCOPE_LIMIT_EXCEEDED'}
    end
    ends = now + absolute
    redis.call('HSET', scope, 'owner', owner, 'grant', grant, 'end', ends, 'count', 0, 'charge', 4096)
else
    local fields = redis.call('HMGET', scope, 'owner', 'grant', 'end')
    if not fields[1] then return {0, 'SCOPE_EXPIRED'} end
    if fields[1] ~= owner then return {0, 'SCOPE_FORBIDDEN'} end
    ends = tonumber(fields[3])
    if fields[2] ~= grant or now >= ends or op == 'expire' then
        redis.call('DEL', scope)
        redis.call('ZREM', active, id)
        if fields[2] ~= grant or now >= ends then return {0, 'SCOPE_EXPIRED'} end
        return {1}
    end
end
local deadline = math.min(now + idle, ends)
redis.call('PEXPIREAT', scope, deadline)
redis.call('ZADD', active, deadline, id)
if op == 'create' or op == 'validate' then return {1} end

local domain, prefix, value = ARGV[10], ARGV[11], ARGV[12]
if op == 'resolve' then
    local original = redis.call('HGET', scope, 'r:' .. domain .. ':' .. value)
    if not original then return {0, 'TOKEN_UNKNOWN'} end
    return {1, original}
end
local key = 'f:' .. domain .. ':' .. value
local existing = redis.call('HGET', scope, key)
if existing then return {1, existing} end
local sequence = 's:' .. domain
local prev = tonumber(redis.call('HGET', scope, sequence) or 0)
local count = tonumber(redis.call('HGET', scope, 'count'))
local charge = tonumber(redis.call('HGET', scope, 'charge')) + tonumber(ARGV[13])
if prev == 0 then charge = charge + 1024 end
if count >= tonumber(ARGV[8]) or charge > tonumber(ARGV[9]) then return {0, 'TOKEN_LIMIT_EXCEEDED'} end
local token = prefix .. '_' .. tostring(prev + 1)
redis.call('HSET', scope, key, token, 'r:' .. domain .. ':' .. token, value, sequence, prev + 1, 'count', count + 1, 'charge', charge)
return {1, token}

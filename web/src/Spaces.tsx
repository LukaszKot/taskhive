import { useState } from 'react'

export interface Space {
  id: string
  name: string
  role: 'Owner' | 'Admin' | 'Member'
  emoji: string | null
  colour: string
}

export type Api = (path: string, method?: string, body?: unknown) => Promise<Response>

interface Member {
  id: string
  name: string | null
  email: string | null
  role: Space['role']
  isYou: boolean
}

const colours: Record<string, string> = {
  Red: '#e5484d',
  Orange: '#f76b15',
  Yellow: '#ffc53d',
  Green: '#30a46c',
  Teal: '#12a594',
  Blue: '#0090ff',
  Purple: '#8e4ec6',
  Pink: '#d6409f',
  Grey: '#8b8d98',
}

export function SpaceSwitcher({
  spaces,
  selectedId,
  onSelect,
  api,
  onChanged,
}: {
  spaces: Space[]
  selectedId: string | undefined
  onSelect: (id: string) => void
  api: Api
  onChanged: (selectId?: string) => void
}) {
  return (
    <nav aria-label="Spaces">
      {spaces.map((space) => (
        <button
          key={space.id}
          aria-label={space.name}
          aria-pressed={space.id === selectedId}
          title={space.name}
          onClick={() => onSelect(space.id)}
        >
          <SpaceAvatar space={space} />
        </button>
      ))}
      <AddSpace api={api} onCreated={onChanged} />
    </nav>
  )
}

function SpaceAvatar({ space }: { space: Space }) {
  return (
    <span
      style={{
        display: 'inline-flex',
        alignItems: 'center',
        justifyContent: 'center',
        width: '2rem',
        height: '2rem',
        borderRadius: '0.5rem',
        background: colours[space.colour] ?? colours.Blue,
        color: 'white',
      }}
    >
      {space.emoji ?? space.name.charAt(0).toUpperCase()}
    </span>
  )
}

function AddSpace({ api, onCreated }: { api: Api; onCreated: (selectId?: string) => void }) {
  const [open, setOpen] = useState(false)
  const [name, setName] = useState('')
  const [error, setError] = useState<string>()

  if (!open) {
    return <button onClick={() => setOpen(true)}>+ Add a Space</button>
  }

  async function create(event: React.FormEvent) {
    event.preventDefault()
    const response = await api('/api/v1/spaces', 'POST', { name })
    if (!response.ok) {
      setError(await problemTitle(response))
      return
    }
    const created = (await response.json()) as Space
    setOpen(false)
    setName('')
    onCreated(created.id)
  }

  return (
    <form onSubmit={create}>
      <label>
        New space name
        <input value={name} onChange={(e) => setName(e.target.value)} required />
      </label>
      <button type="submit">Create</button>
      {error && <p role="alert">{error}</p>}
    </form>
  )
}

export function SpacePanel({
  space,
  api,
  onChanged,
}: {
  space: Space
  api: Api
  onChanged: (selectId?: string) => void
}) {
  const [error, setError] = useState<string>()

  async function send(path: string, method: string, body?: unknown, selectId?: string) {
    const response = await api(path, method, body)
    if (!response.ok) {
      setError(await problemTitle(response))
      return
    }
    setError(undefined)
    onChanged(selectId)
  }

  const path = `/api/v1/spaces/${space.id}`

  return (
    <section>
      <h2>{space.name}</h2>
      {space.role !== 'Member' && (
        <SpaceSettings
          key={space.id}
          space={space}
          onSave={(settings) => send(path, 'PUT', settings, space.id)}
        />
      )}
      <Members key={`members-${space.id}`} space={space} api={api} onChanged={() => onChanged(space.id)} />
      <LeaveSpace
        key={`leave-${space.id}`}
        space={space}
        api={api}
        onLeave={(successorId) =>
          send(`${path}/members/me${successorId ? `?successorId=${successorId}` : ''}`, 'DELETE')
        }
      />
      {space.role === 'Owner' && <DeleteSpace key={space.id} space={space} onDelete={() => send(path, 'DELETE')} />}
      {error && <p role="alert">{error}</p>}
    </section>
  )
}

function SpaceSettings({
  space,
  onSave,
}: {
  space: Space
  onSave: (settings: { name: string; emoji: string | null; colour: string }) => void
}) {
  const [name, setName] = useState(space.name)
  const [emoji, setEmoji] = useState(space.emoji ?? '')
  const [colour, setColour] = useState(space.colour)

  return (
    <form
      onSubmit={(event) => {
        event.preventDefault()
        onSave({ name, emoji: emoji || null, colour })
      }}
    >
      <label>
        Name
        <input value={name} onChange={(e) => setName(e.target.value)} required />
      </label>
      <label>
        Emoji
        <input value={emoji} onChange={(e) => setEmoji(e.target.value)} />
      </label>
      <label>
        Colour
        <select value={colour} onChange={(e) => setColour(e.target.value)}>
          {Object.keys(colours).map((name) => (
            <option key={name}>{name}</option>
          ))}
        </select>
      </label>
      <button type="submit">Save</button>
    </form>
  )
}

function Members({ space, api, onChanged }: { space: Space; api: Api; onChanged: () => void }) {
  const [members, setMembers] = useState<Member[]>()
  const [error, setError] = useState<string>()
  const path = `/api/v1/spaces/${space.id}/members`

  async function load() {
    const response = await api(path)
    if (!response.ok) {
      setError(await problemTitle(response))
      return
    }
    setMembers((await response.json()) as Member[])
  }

  async function change(member: Member, method: string, body?: unknown) {
    const response = await api(`${path}/${member.id}`, method, body)
    if (!response.ok) {
      setError(await problemTitle(response))
      return
    }
    setError(undefined)
    await load()
    onChanged()
  }

  if (!members) {
    return <button onClick={load}>Members</button>
  }

  const manages = space.role !== 'Member'

  return (
    <section>
      <ul aria-label="Members">
        {members.map((member) => {
          const name = memberName(member)
          return (
            <li key={member.id}>
              <span>
                {name}
                {member.isYou && ' (you)'} · {member.role}
              </span>
              {manages && !member.isYou && member.role !== 'Owner' && (
                <>
                  {member.role === 'Admin' ? (
                    <button onClick={() => change(member, 'PUT', { role: 'Member' })}>Make {name} a member</button>
                  ) : (
                    <button onClick={() => change(member, 'PUT', { role: 'Admin' })}>Make {name} an admin</button>
                  )}
                  {space.role === 'Owner' && (
                    <button onClick={() => change(member, 'PUT', { role: 'Owner' })}>Make {name} owner</button>
                  )}
                  <button onClick={() => change(member, 'DELETE')}>Remove {name}</button>
                </>
              )}
            </li>
          )
        })}
      </ul>
      {error && <p role="alert">{error}</p>}
    </section>
  )
}

function LeaveSpace({
  space,
  api,
  onLeave,
}: {
  space: Space
  api: Api
  onLeave: (successorId?: string) => void
}) {
  const [others, setOthers] = useState<Member[]>()
  const [successorId, setSuccessorId] = useState('')

  async function start() {
    if (space.role !== 'Owner') {
      onLeave()
      return
    }
    const response = await api(`/api/v1/spaces/${space.id}/members`)
    const members = response.ok ? ((await response.json()) as Member[]).filter((member) => !member.isYou) : []
    if (members.length === 0) {
      onLeave()
      return
    }
    setOthers(members)
  }

  if (!others) {
    return <button onClick={start}>Leave space</button>
  }

  return (
    <div role="group" aria-label="Leave space">
      <label>
        Next owner
        <select value={successorId} onChange={(e) => setSuccessorId(e.target.value)}>
          <option value="">Longest-standing admin or member</option>
          {others.map((member) => (
            <option key={member.id} value={member.id}>
              {memberName(member)}
            </option>
          ))}
        </select>
      </label>
      <button onClick={() => onLeave(successorId || undefined)}>Leave</button>
      <button onClick={() => setOthers(undefined)}>Cancel</button>
    </div>
  )
}

function memberName(member: Member): string {
  return member.name ?? member.email ?? 'Unnamed member'
}

function DeleteSpace({ space, onDelete }: { space: Space; onDelete: () => void }) {
  const [confirming, setConfirming] = useState(false)
  const [typed, setTyped] = useState('')

  if (!confirming) {
    return <button onClick={() => setConfirming(true)}>Delete space</button>
  }

  return (
    <div role="group" aria-label="Delete space">
      <p>Deleting {space.name} removes all its data for every member.</p>
      <label>
        Type {space.name} to confirm
        <input value={typed} onChange={(e) => setTyped(e.target.value)} />
      </label>
      <button disabled={typed !== space.name} onClick={onDelete}>
        Delete
      </button>
      <button onClick={() => setConfirming(false)}>Cancel</button>
    </div>
  )
}

async function problemTitle(response: Response): Promise<string> {
  try {
    const problem = (await response.json()) as { title?: string }
    return problem.title ?? `Request failed (${response.status}).`
  } catch {
    return `Request failed (${response.status}).`
  }
}

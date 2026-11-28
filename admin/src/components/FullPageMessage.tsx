interface Action {
  label: string
  onClick: () => void
}

interface FullPageMessageProps {
  title: string
  description?: string
  actions?: Action[]
}

/** Centered message used outside the layout (session loading / session error). */
export function FullPageMessage({ title, description, actions = [] }: FullPageMessageProps) {
  return (
    <div className="flex min-h-screen flex-col items-center justify-center gap-3 px-4 text-center">
      <p className="text-lg font-semibold text-slate-800">{title}</p>
      {description && <p className="max-w-md text-sm text-slate-600">{description}</p>}
      {actions.length > 0 && (
        <div className="mt-2 flex gap-2">
          {actions.map((action) => (
            <button
              key={action.label}
              type="button"
              onClick={action.onClick}
              className="rounded-md border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-100"
            >
              {action.label}
            </button>
          ))}
        </div>
      )}
    </div>
  )
}

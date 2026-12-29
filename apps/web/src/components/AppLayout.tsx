import { useEffect, useRef, useState, useSyncExternalStore, type ReactNode } from 'react'
import { Link, NavLink, useNavigate } from 'react-router-dom'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { logout } from '../api/auth'
import { documentosApi } from '../api/documentos'
import { manutencoesApi } from '../api/manutencoes'
import type { Role } from '../api/types'
import { pode } from '../auth/permissions'
import { notificarMudancaDeSessao, useSession } from '../auth/useSession'
import type { AcaoDeNavegacao } from '../lib/acaoDeNavegacao'
import { iniciais } from '../lib/format'
import { gravarPreferencia, lerPreferenciaBooleana } from '../lib/preferencias'
import { BotaoAtualizar } from './BotaoAtualizar'
import { LogoMark } from './Logo'
import { SeletorTema } from './SeletorTema'
import {
  ChevronDownIcon,
  ChevronLeftIcon,
  ChevronRightIcon,
  DinheiroIcon,
  DocumentoIcon,
  FuelIcon,
  ReciboIcon,
  GridIcon,
  IndicadorIcon,
  HistoricoIcon,
  LogoutIcon,
  ClipboardIcon,
  MailIcon,
  MenuIcon,
  MotoristaIcon,
  PinIcon,
  PlanilhaIcon,
  PlusIcon,
  RouteIcon,
  TruckIcon,
  UsersIcon,
  WrenchIcon,
  XIcon,
} from './icons'

const SIDEBAR_KEY = 'frota360.sidebarExpanded'
/** Espelha o `@media (max-width: 899px)` da casca em design-system.css. */
const TELA_ESTREITA = '(max-width: 899px)'

const mutedText = 'var(--color-text-muted)'

interface ItemNav {
  to: string
  rotulo: string
  icone: ReactNode
}

interface CategoriaNav {
  titulo: string
  itens: ItemNav[]
}

const VEICULOS: ItemNav = { to: '/veiculos', rotulo: 'Veículos', icone: <TruckIcon size={20} /> }
const MANUTENCOES: ItemNav = { to: '/manutencoes', rotulo: 'Manutenções', icone: <WrenchIcon size={20} /> }
const DOCUMENTOS: ItemNav = { to: '/documentos', rotulo: 'Documentos', icone: <DocumentoIcon size={20} /> }
const ABASTECIMENTOS: ItemNav = { to: '/abastecimentos', rotulo: 'Abastecimentos', icone: <FuelIcon size={20} /> }

// Para o motorista o menu separa o que ele **faz** do que ele só **consulta**.
const CATEGORIAS_DO_MOTORISTA: CategoriaNav[] = [
  {
    titulo: 'Operação',
    itens: [{ to: '/minhas-rotas', rotulo: 'Minhas rotas', icone: <RouteIcon size={20} /> }, ABASTECIMENTOS],
  },
  { titulo: 'Visualização', itens: [VEICULOS, MANUTENCOES] },
]

const CATEGORIAS_DA_GESTAO: CategoriaNav[] = [
  {
    titulo: 'Operação',
    itens: [
      { to: '/dashboard', rotulo: 'Visão geral', icone: <GridIcon size={20} /> },
      { to: '/indicadores', rotulo: 'Indicadores', icone: <IndicadorIcon size={20} /> },
      MANUTENCOES,
      VEICULOS,
      { to: '/rotas', rotulo: 'Rotas', icone: <RouteIcon size={20} /> },
      { to: '/motoristas', rotulo: 'Motoristas', icone: <MotoristaIcon size={20} /> },
      DOCUMENTOS,
    ],
  },
  {
    titulo: 'Financeiro',
    itens: [
      { to: '/custos', rotulo: 'Custos', icone: <DinheiroIcon size={20} /> },
      ABASTECIMENTOS,
      { to: '/despesas', rotulo: 'Despesas', icone: <ReciboIcon size={20} /> },
    ],
  },
]

/** Os cinco catálogos e a importação têm hoje o mesmo predicado; se um divergir, ele precisa de guarda própria. */
const PARAMETRIZACAO: CategoriaNav = {
  titulo: 'Parametrização',
  itens: [
    { to: '/categorias-veiculo', rotulo: 'Categorias de veículo', icone: <ClipboardIcon size={20} /> },
    { to: '/tipos-manutencao', rotulo: 'Tipos de manutenção', icone: <ClipboardIcon size={20} /> },
    { to: '/tipos-despesa', rotulo: 'Tipos de despesa', icone: <ClipboardIcon size={20} /> },
    { to: '/tipos-combustivel', rotulo: 'Tipos de combustível', icone: <ClipboardIcon size={20} /> },
    { to: '/postos', rotulo: 'Postos', icone: <PinIcon size={20} /> },
    { to: '/importar', rotulo: 'Importar planilha', icone: <PlanilhaIcon size={20} /> },
  ],
}

const CONTROLE: CategoriaNav = {
  titulo: 'Controle',
  itens: [
    { to: '/usuarios', rotulo: 'Usuários', icone: <UsersIcon size={20} /> },
    { to: '/convites', rotulo: 'Convites', icone: <MailIcon size={20} /> },
    { to: '/auditoria', rotulo: 'Auditoria', icone: <HistoricoIcon size={20} /> },
  ],
}

function categoriasDo(role?: Role): CategoriaNav[] {
  if (pode.verMinhasRotas(role)) return CATEGORIAS_DO_MOTORISTA
  return [
    ...CATEGORIAS_DA_GESTAO,
    ...(pode.editarTiposManutencao(role) ? [PARAMETRIZACAO] : []),
    ...(pode.gerenciarUsuarios(role) ? [CONTROLE] : []),
  ]
}

function assinarTelaEstreita(avisar: () => void) {
  const consulta = window.matchMedia?.(TELA_ESTREITA)
  consulta?.addEventListener?.('change', avisar)
  return () => consulta?.removeEventListener?.('change', avisar)
}

function useTelaEstreita(): boolean {
  return useSyncExternalStore(assinarTelaEstreita, () => window.matchMedia?.(TELA_ESTREITA).matches ?? false)
}

/** O que pede ação em cada tela, pelo caminho do item. */
type Pendencias = Record<string, { quantidade: number; descricao: string }>

function ItemDoMenu({
  item,
  expandido,
  pendencia,
  onNavegar,
}: {
  item: ItemNav
  expandido: boolean
  pendencia?: Pendencias[string]
  onNavegar: () => void
}) {
  return (
    <NavLink to={item.to} className="menu-item" title={expandido ? undefined : item.rotulo} onClick={onNavegar}>
      {item.icone}
      {expandido && <span className="truncate">{item.rotulo}</span>}
      {!!pendencia?.quantidade && (
        <span className="menu-contador" title={`${pendencia.quantidade} ${pendencia.descricao}`}>
          {pendencia.quantidade}
        </span>
      )}
    </NavLink>
  )
}

function CategoriaDoMenu({
  categoria,
  expandido,
  pendencias,
  onNavegar,
}: {
  categoria: CategoriaNav
  expandido: boolean
  pendencias: Pendencias
  onNavegar: () => void
}) {
  // Persistida porque cada página monta o próprio `AppLayout`: em estado local, a categoria
  // recolhida reabriria a cada navegação.
  const chave = `frota360.menu.${categoria.titulo}`
  const [aberta, setAberta] = useState(() => lerPreferenciaBooleana(chave, true))

  function alternar() {
    gravarPreferencia(chave, !aberta)
    setAberta(!aberta)
  }

  return (
    <div>
      {expandido && (
        <button type="button" className="menu-categoria" onClick={alternar} aria-expanded={aberta}>
          {categoria.titulo}
          <span className="ml-auto flex" style={{ transform: aberta ? undefined : 'rotate(-90deg)' }}>
            <ChevronDownIcon size={16} />
          </span>
        </button>
      )}
      {(!expandido || aberta) &&
        categoria.itens.map((item) => (
          <ItemDoMenu
            key={item.to}
            item={item}
            expandido={expandido}
            pendencia={pendencias[item.to]}
            onNavegar={onNavegar}
          />
        ))}
    </div>
  )
}

const LANCAMENTOS: (ItemNav & { permitido: (role?: Role) => boolean })[] = [
  { to: '/rotas', rotulo: 'Rota', icone: <RouteIcon size={20} />, permitido: pode.editarRotas },
  { to: '/abastecimentos', rotulo: 'Abastecimento', icone: <FuelIcon size={20} />, permitido: pode.lancarAbastecimento },
  { to: '/despesas', rotulo: 'Despesa', icone: <ReciboIcon size={20} />, permitido: pode.lancarDespesa },
  { to: '/manutencoes', rotulo: 'Manutenção', icone: <WrenchIcon size={20} />, permitido: pode.editarManutencoes },
]

function MenuLancar({ role }: { role?: Role }) {
  const [aberto, setAberto] = useState(false)
  const raiz = useRef<HTMLDivElement>(null)
  const botao = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    if (!aberto) return

    function aoClicarFora(e: PointerEvent) {
      if (!raiz.current?.contains(e.target as Node)) setAberto(false)
    }
    function aoTeclar(e: KeyboardEvent) {
      if (e.key !== 'Escape') return
      setAberto(false)
      botao.current?.focus()
    }

    document.addEventListener('pointerdown', aoClicarFora)
    document.addEventListener('keydown', aoTeclar)
    return () => {
      document.removeEventListener('pointerdown', aoClicarFora)
      document.removeEventListener('keydown', aoTeclar)
    }
  }, [aberto])

  const acao: AcaoDeNavegacao = { tipo: 'lancar' }

  return (
    <div ref={raiz} className="lancar">
      <button
        ref={botao}
        type="button"
        className="btn btn-primary"
        aria-expanded={aberto}
        onClick={() => setAberto((v) => !v)}
      >
        <PlusIcon size={18} />
        Lançar
      </button>
      {aberto && (
        <div className="lancar-lista">
          {LANCAMENTOS.filter((l) => l.permitido(role)).map((l) => (
            <Link key={l.to} to={l.to} state={{ acao }} onClick={() => setAberto(false)}>
              {l.icone}
              {l.rotulo}
            </Link>
          ))}
        </div>
      )}
    </div>
  )
}

export function AppLayout({ children }: { children: ReactNode }) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const user = useSession()
  const gestao = pode.verDashboard(user?.role)
  const telaEstreita = useTelaEstreita()

  const [expandido, setExpandido] = useState(() => lerPreferenciaBooleana(SIDEBAR_KEY, true))
  const [gavetaAberta, setGavetaAberta] = useState(false)
  const mostrarRotulos = expandido || telaEstreita
  const gaveta = telaEstreita && gavetaAberta

  const menu = useRef<HTMLElement>(null)
  const botaoAbrir = useRef<HTMLButtonElement>(null)
  const botaoFechar = useRef<HTMLButtonElement>(null)

  // Os dois endpoints respondem 403 ao motorista.
  const manutencoesQuery = useQuery({
    queryKey: ['manutencoes', 'resumo'],
    queryFn: manutencoesApi.resumo,
    enabled: gestao,
  })
  const documentosQuery = useQuery({
    queryKey: ['documentos', 'resumo'],
    queryFn: documentosApi.resumo,
    enabled: gestao,
  })
  const manutencoes = manutencoesQuery.data
  const documentos = documentosQuery.data
  const pendencias: Pendencias = {
    [MANUTENCOES.to]: {
      quantidade: manutencoes ? manutencoes.atrasadas + manutencoes.vencendo : 0,
      descricao: 'atrasadas ou vencendo',
    },
    [DOCUMENTOS.to]: {
      quantidade: documentos ? documentos.vencidos + documentos.vencendo : 0,
      descricao: 'vencidos ou vencendo',
    },
  }

  useEffect(() => {
    menu.current?.querySelector('[aria-current="page"]')?.scrollIntoView?.({ block: 'nearest' })
  }, [])

  useEffect(() => {
    if (!gaveta) return
    const abrir = botaoAbrir.current
    botaoFechar.current?.focus()

    function aoTeclar(e: KeyboardEvent) {
      if (e.key === 'Escape') setGavetaAberta(false)
    }
    document.addEventListener('keydown', aoTeclar)
    return () => {
      document.removeEventListener('keydown', aoTeclar)
      abrir?.focus()
    }
  }, [gaveta])

  function alternarMenu() {
    gravarPreferencia(SIDEBAR_KEY, !expandido)
    setExpandido(!expandido)
  }

  async function handleLogout() {
    await logout()
    notificarMudancaDeSessao()
    queryClient.clear()
    navigate('/login', { replace: true })
  }

  const alternador = (
    <button type="button" className="btn btn-icon flex-none" onClick={alternarMenu} aria-label="Expandir ou recolher menu">
      {expandido ? <ChevronLeftIcon size={20} /> : <ChevronRightIcon size={20} />}
    </button>
  )

  return (
    <div className="casca">
      <aside
        ref={menu}
        className={mostrarRotulos ? 'casca-menu' : 'casca-menu casca-menu-recolhido'}
        data-aberto={gaveta}
      >
        <div className="flex items-center gap-3 pb-3">
          <span className="marca-bloco">
            <LogoMark size={28} tom="claro" />
          </span>
          {mostrarRotulos && (
            <>
              <div className="min-w-0 flex-1" title={user?.nomeEmpresa || undefined}>
                <div className="text-[17px] leading-tight font-semibold">Frota 360</div>
                {user?.nomeEmpresa && (
                  <div className="truncate text-sm" style={{ color: mutedText }}>
                    {user.nomeEmpresa}
                  </div>
                )}
              </div>
              {telaEstreita ? (
                <button
                  ref={botaoFechar}
                  type="button"
                  className="btn btn-icon flex-none"
                  onClick={() => setGavetaAberta(false)}
                  aria-label="Fechar menu"
                >
                  <XIcon size={20} />
                </button>
              ) : (
                alternador
              )}
            </>
          )}
        </div>
        {!mostrarRotulos && alternador}

        <nav className="casca-menu-lista" aria-label="Principal">
          {categoriasDo(user?.role).map((categoria) => (
            <CategoriaDoMenu
              key={categoria.titulo}
              categoria={categoria}
              expandido={mostrarRotulos}
              pendencias={pendencias}
              onNavegar={() => setGavetaAberta(false)}
            />
          ))}
        </nav>

        <div className={mostrarRotulos ? 'flex items-center gap-1 pt-2' : 'flex flex-col items-center gap-1 pt-2'}>
          {/* Sem gate de papel: editar o próprio cadastro vale para todas as roles. */}
          <NavLink to="/perfil" className="menu-usuario" title="Meu perfil">
            <span className="avatar">{iniciais(user?.nome ?? '')}</span>
            <span className={mostrarRotulos ? 'min-w-0' : 'sr-only'}>
              <span className="block truncate font-semibold">{user?.nome ?? 'Usuário'}</span>
              <span className="block text-sm" style={{ color: mutedText }}>
                {user?.role ?? '—'}
              </span>
            </span>
          </NavLink>
          <button type="button" className="btn btn-icon flex-none" aria-label="Sair" title="Sair" onClick={handleLogout}>
            <LogoutIcon size={20} />
          </button>
        </div>
      </aside>

      {gaveta && (
        <button
          type="button"
          className="casca-veu"
          aria-hidden="true"
          tabIndex={-1}
          onClick={() => setGavetaAberta(false)}
        />
      )}

      {/* `inert` prende o foco na gaveta: o resto da tela sai da ordem do Tab enquanto ela está aberta. */}
      <div className="casca-conteudo" inert={gaveta}>
        <header className="casca-topo">
          <button
            ref={botaoAbrir}
            type="button"
            className="btn btn-icon casca-abrir"
            aria-label="Abrir menu"
            aria-expanded={gavetaAberta}
            onClick={() => setGavetaAberta(true)}
          >
            <MenuIcon size={22} />
          </button>
          <SeletorTema />
          {gestao && <MenuLancar role={user?.role} />}
        </header>

        <main className="casca-painel">{children}</main>
      </div>
    </div>
  )
}

/** Cabeçalho padrão das páginas internas. */
export function PageHeader({
  titulo,
  subtitulo,
  acoes,
}: {
  titulo: string
  subtitulo?: string
  acoes?: ReactNode
}) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-x-6 gap-y-3">
      <div className="min-w-0 flex-[1_1_320px]">
        <h1 className="m-0">{titulo}</h1>
        {subtitulo && (
          <p className="mt-1 mb-0 max-w-[90ch]" style={{ color: mutedText }}>
            {subtitulo}
          </p>
        )}
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <BotaoAtualizar />
        {acoes}
      </div>
    </div>
  )
}

/** Lista de mensagens de erro no padrão do design (usada em formulários e telas). */
export function ErrorList({ mensagens }: { mensagens: string[] }) {
  if (mensagens.length === 0) return null
  return (
    <ul className="m-0 list-none p-0" style={{ color: 'var(--color-danger)' }}>
      {mensagens.map((msg) => (
        <li key={msg}>{msg}</li>
      ))}
    </ul>
  )
}

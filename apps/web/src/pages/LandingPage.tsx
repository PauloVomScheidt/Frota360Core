import { useEffect, useRef, useState, type CSSProperties, type FormEvent, type ReactNode, type RefObject } from 'react'
import { Link } from 'react-router-dom'
import caminhao from '../assets/caminhao-lateral.svg'
import colinas from '../assets/colinas.svg'
import { CheckIcon, PlusIcon, WhatsappIcon, XIcon } from '../components/icons'
import { Wordmark } from '../components/Logo'
import { SeletorTema } from '../components/SeletorTema'
import { formatKm } from '../lib/format'
import { FAIXA_AVISO, textoKmRestantes } from '../lib/manutencao'
import '../styles/landing.css'

const WHATSAPP = '5547991120404'
const EMAIL = 'phsvscheidt2003@gmail.com'
const LINK_WHATS = `https://wa.me/${WHATSAPP}`
const LINK_EMAIL = `mailto:${EMAIL}`

const ANCORAS = [
  { href: '#recursos', texto: 'Recursos' },
  { href: '#como-funciona', texto: 'Como funciona' },
  { href: '#permissoes', texto: 'Permissões' },
  { href: '#duvidas', texto: 'Dúvidas' },
]

const KM_MINIMO = 50_800
const KM_MAXIMO = 52_400
const KM_INICIAL = 51_760
const KM_DA_TROCA = 52_000
const INTERVALO_DA_DEMO = 10_000

const FILA_FIXA = [
  { veiculo: 'Fiorino 2', servico: 'Rodízio de pneus', previsto: 42_200, faltam: 298 },
  { veiculo: 'Van de entregas', servico: 'Revisão de freios', previsto: 63_600, faltam: 870 },
  { veiculo: 'Truck Refrigerado', servico: 'Troca de filtros', previsto: 120_400, faltam: 2_100 },
]

const COMPARATIVO = [
  { item: 'Quilometragem atual', planilha: 'Depende de alguém lembrar', app: 'Sobe sozinha a cada rota e abastecimento' },
  { item: 'Próxima revisão', planilha: 'Só aparece quando o carro para', app: 'Vai para o topo da lista antes de vencer' },
  { item: 'Quem rodou por último', planilha: 'Some no histórico de versões', app: 'Fica na rota e no veículo' },
  { item: 'Quanto custa cada veículo', planilha: 'Uma tarde somando notas', app: 'Custo por km calculado todo mês' },
  { item: 'Quem pode apagar dados', planilha: 'Qualquer um com o link', app: 'Só administrador e supervisor' },
]

const CUSTO_MENSAL = [
  { mes: 'jul', partes: [63, 23, 18] },
  { mes: 'ago', partes: [66, 33, 20] },
  { mes: 'set', partes: [66, 26, 19] },
  { mes: 'out', partes: [77, 30, 22] },
  { mes: 'nov', partes: [83, 51, 22] },
  { mes: 'dez', partes: [66, 29, 19] },
]
const SERIES = [
  { rotulo: 'Combustível', cor: 'var(--grafico-1)' },
  { rotulo: 'Manutenção', cor: 'var(--grafico-2)' },
  { rotulo: 'Despesas', cor: 'var(--grafico-3)' },
]

const FROTA_AGORA = [
  { veiculo: 'Caminhão Baú 1', motorista: 'Carlos Mendes', emRota: true },
  { veiculo: 'Fiorino 2', motorista: 'Júlia Rocha', emRota: false },
  { veiculo: 'Van de entregas', motorista: 'Pedro Alves', emRota: true },
]

const PASSOS = [
  { titulo: 'A gente conversa', texto: 'Você mostra como controla a frota hoje e o que precisa sair da planilha primeiro.' },
  {
    titulo: 'Configuramos sua empresa',
    texto: 'Criamos o ambiente, importamos sua planilha e abrimos o acesso do administrador.',
  },
  { titulo: 'Você convida a equipe', texto: 'Cada pessoa recebe um e-mail com o papel definido, cria a senha e entra.' },
]

const GARANTIAS = [
  { titulo: 'Dados isolados por empresa', texto: 'Um usuário nunca enxerga a frota de outra empresa.' },
  { titulo: 'Acesso só por convite', texto: 'Não existe cadastro aberto. O convite tem validade e uso único.' },
  { titulo: 'Tudo fica registrado', texto: 'A auditoria mostra quem mudou o quê e quando.' },
]

// Mesma ordem das colunas do <thead>. O texto no lugar do booleano é um "sim" com ressalva.
const PAPEIS_DA_MATRIZ = ['admin', 'supervisor', 'operador', 'motorista'] as const

const MATRIZ: ({ acao: string } & Record<(typeof PAPEIS_DA_MATRIZ)[number], boolean | string>)[] = [
  { acao: 'Ver custos e rotas de toda a frota', admin: true, supervisor: true, operador: true, motorista: false },
  { acao: 'Abrir e encerrar rotas', admin: true, supervisor: true, operador: true, motorista: 'Só as suas' },
  { acao: 'Lançar abastecimentos', admin: true, supervisor: true, operador: true, motorista: 'Só os seus' },
  { acao: 'Cadastrar veículos', admin: true, supervisor: true, operador: false, motorista: false },
  { acao: 'Agendar e concluir manutenções', admin: true, supervisor: true, operador: false, motorista: false },
  { acao: 'Excluir registros', admin: true, supervisor: true, operador: false, motorista: false },
  { acao: 'Convidar e gerenciar usuários', admin: true, supervisor: false, operador: false, motorista: false },
]

const DUVIDAS = [
  {
    p: 'Tenho só 8 veículos. Não é grande demais para mim?',
    r: 'Não. O painel é o mesmo para 8 ou 300 veículos, e frota pequena é justamente a que a planilha bagunça primeiro.',
  },
  {
    p: 'Meu motorista precisa usar o sistema?',
    r: 'Só se você quiser. Com o papel de Motorista ele abre e encerra as próprias rotas e lança abastecimentos pelo navegador do celular. Sem isso, o escritório lança.',
  },
  { p: 'Preciso instalar algo?', r: 'Não. Roda no navegador do computador ou do celular.' },
  {
    p: 'Dá para levar meus dados atuais?',
    r: 'Sim. Na implantação a gente importa a sua planilha de motoristas e veículos junto com você.',
  },
  {
    p: 'E se alguém sair da empresa?',
    r: 'O administrador desativa o usuário, a sessão cai na hora e o histórico continua intacto.',
  },
  { p: 'Quanto custa?', r: 'Depende do tamanho da frota. A gente fecha isso na conversa inicial, sem compromisso.' },
]

const TAMANHOS_FROTA = ['Até 10 veículos', '11 a 50 veículos', '51 a 200 veículos', 'Mais de 200 veículos']

function prefereMenosMovimento() {
  return window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false
}

/**
 * Cada seção nasce oculta e aparece ao entrar na viewport. Quem prefere menos movimento não
 * recebe sequer a classe que começa oculta: o conteúdo nunca é escondido para essa pessoa.
 */
function useRevelarSecoes(raizRef: RefObject<HTMLDivElement | null>) {
  useEffect(() => {
    if (prefereMenosMovimento() || !window.IntersectionObserver) return
    const secoes = Array.from(raizRef.current?.querySelectorAll<HTMLElement>('.lp-secao') ?? [])
    secoes.forEach((el) => el.classList.add('lp-revela'))
    const io = new IntersectionObserver(
      (entradas) => {
        entradas.forEach((e) => {
          if (!e.isIntersecting) return
          e.target.classList.add('is-visivel')
          io.unobserve(e.target)
        })
      },
      { rootMargin: '0px 0px -12% 0px' },
    )
    secoes.forEach((el) => io.observe(el))
    return () => io.disconnect()
  }, [raizRef])
}

/** Região rolável precisa ser focável para quem navega só pelo teclado. */
function Rolagem({ rotulo, children }: { rotulo: string; children: ReactNode }) {
  return (
    <div className="lp-rolagem" tabIndex={0} role="region" aria-label={rotulo}>
      {children}
    </div>
  )
}

function Topo() {
  return (
    <header className="lp-wrap lp-topo">
      <Link to="/" aria-label="Frota 360 — início">
        <Wordmark altura={34} tom="claro" />
      </Link>
      <nav className="lp-so-largo lp-ancoras" aria-label="Seções da página">
        {ANCORAS.map((a) => (
          <a key={a.href} href={a.href}>
            {a.texto}
          </a>
        ))}
      </nav>
      <div className="lp-topo-acoes">
        <div className="lp-so-largo">
          <SeletorTema />
        </div>
        <Link to="/login" className="lp-btn lp-btn-hero">
          Entrar
        </Link>
      </div>
    </header>
  )
}

function Hero() {
  return (
    <div className="lp-moldura">
      <div className="lp-hero">
        <img src={colinas} alt="" className="lp-colinas" />
        <div className="lp-estrada" />
        <Topo />
        <div className="lp-wrap lp-hero-texto">
          <h1>A revisão avisa antes de virar oficina.</h1>
          <p>O Frota 360 acompanha a quilometragem de cada veículo e mostra qual manutenção resolver primeiro.</p>
          <div className="lp-hero-ctas">
            <a href="#demonstracao" className="lp-btn lp-btn-g lp-btn-claro">
              Ver com a minha frota
            </a>
            <a href={LINK_WHATS} className="lp-btn lp-btn-g lp-btn-hero">
              <WhatsappIcon size={20} />
              Chamar no WhatsApp
            </a>
          </div>
          <span className="lp-hero-nota">Implantação assistida, sem cartão de crédito</span>
        </div>
      </div>
    </div>
  )
}

function situacaoDaDemo(faltam: number) {
  if (faltam < 0) return { barra: 'var(--color-danger-barra)', texto: 'var(--color-danger)' }
  if (faltam <= FAIXA_AVISO) return { barra: 'var(--color-warning-barra)', texto: 'var(--color-warning)' }
  return { barra: 'var(--color-accent)', texto: 'var(--color-text-2)' }
}

function avisoDaDemo(faltam: number, posicao: number) {
  if (faltam < 0) {
    return { titulo: 'Passou do ponto', texto: 'A troca de óleo está atrasada e lidera a fila.', classe: 'lp-aviso lp-aviso-perigo' }
  }
  if (faltam <= FAIXA_AVISO) {
    return {
      titulo: 'Hora de agendar',
      texto: `Entrou na faixa de ${formatKm(FAIXA_AVISO)} e está em ${posicao}º na fila.`,
      classe: 'lp-aviso',
    }
  }
  return {
    titulo: 'Em dia',
    texto: `O aviso aparece quando faltarem ${formatKm(FAIXA_AVISO)}.`,
    classe: 'lp-aviso lp-aviso-neutro',
  }
}

function DemonstracaoInterativa() {
  const [km, setKm] = useState(KM_INICIAL)
  const faltam = KM_DA_TROCA - km
  const fila = [
    { veiculo: 'Caminhão Baú 1', servico: 'Troca de óleo', previsto: KM_DA_TROCA, faltam },
    ...FILA_FIXA,
  ].sort((a, b) => a.faltam - b.faltam)
  const posicao = fila.findIndex((f) => f.veiculo === 'Caminhão Baú 1') + 1
  const aviso = avisoDaDemo(faltam, posicao)
  const percurso = (km - KM_MINIMO) / (KM_MAXIMO - KM_MINIMO)

  return (
    <div className="lp-wrap lp-demo">
      <div className="lp-pista">
        <img src={caminhao} alt="" style={{ '--percurso': percurso } as CSSProperties} />
      </div>
      <div className="lp-demo-bloco">
        <div className="lp-demo-veiculo">
          <div>
            <strong className="lp-demo-titulo">Caminhão Baú 1</strong>
            <div className="placa lp-suave">MJU5F71</div>
          </div>
          <div>
            <div className="lp-suave">Odômetro</div>
            <div className="lp-demo-km">{km.toLocaleString('pt-BR')}</div>
          </div>
          <div>
            <label htmlFor="kmDaDemo">Arraste para rodar o veículo</label>
            <input
              id="kmDaDemo"
              type="range"
              min={KM_MINIMO}
              max={KM_MAXIMO}
              step={10}
              value={km}
              aria-valuetext={formatKm(km)}
              onChange={(e) => setKm(Number(e.target.value))}
            />
          </div>
          <div className={aviso.classe} aria-live="polite">
            <strong>{aviso.titulo}</strong>
            {aviso.texto}
          </div>
        </div>
        <div className="lp-demo-fila">
          <div className="lp-demo-cabecalho">
            <strong className="lp-demo-titulo">Fila de manutenção</strong>
            <span className="lp-suave">Dados de demonstração</span>
          </div>
          {fila.map((f) => {
            const cor = situacaoDaDemo(f.faltam)
            const progresso = Math.min(100, Math.max(3, (1 - f.faltam / INTERVALO_DA_DEMO) * 100))
            return (
              <div key={f.veiculo} className={f.veiculo === 'Caminhão Baú 1' ? 'lp-demo-linha is-destaque' : 'lp-demo-linha'}>
                <div>
                  <strong>{f.veiculo}</strong>
                  <div className="lp-suave">
                    {f.servico}, aos {formatKm(f.previsto)}
                  </div>
                </div>
                <div>
                  <div className="barra barra-alta" aria-hidden="true">
                    <span style={{ width: `${progresso}%`, background: cor.barra }} />
                  </div>
                  <div className="lp-demo-falta" style={{ color: cor.texto }}>
                    {textoKmRestantes(f.faltam)}
                  </div>
                </div>
              </div>
            )
          })}
        </div>
      </div>
    </div>
  )
}

function Comparativo() {
  return (
    <section id="comparativo" className="lp-wrap lp-secao">
      <h2>O que muda quando você sai da planilha</h2>
      <Rolagem rotulo="Comparativo entre a planilha e o Frota 360">
        <table className="table lp-comparativo">
          <thead>
            <tr>
              <th scope="col">
                <span className="sr-only">Assunto</span>
              </th>
              <th scope="col">Na planilha</th>
              <th scope="col">No Frota 360</th>
            </tr>
          </thead>
          <tbody>
            {COMPARATIVO.map((c) => (
              <tr key={c.item}>
                <th scope="row">{c.item}</th>
                <td className="lp-suave">{c.planilha}</td>
                <td>{c.app}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </Rolagem>
    </section>
  )
}

function Recurso({ titulo, texto, largo = false, children }: { titulo: string; texto: string; largo?: boolean; children: ReactNode }) {
  return (
    <div className={largo ? 'lp-recurso lp-recurso-largo' : 'lp-recurso'}>
      <div>
        <h3>{titulo}</h3>
        <p>{texto}</p>
      </div>
      {children}
    </div>
  )
}

function Recursos() {
  return (
    <section id="recursos" className="lp-wrap lp-secao">
      <h2>Da rota ao custo por&nbsp;km, tudo em um lugar</h2>
      <div className="lp-recursos">
        <Recurso largo titulo="Descubra qual veículo pesa no bolso" texto="Combustível, manutenção e despesas somados por mês e por veículo.">
          <div className="card lp-recurso-card p-5">
            <div className="flex flex-wrap justify-between gap-x-5 gap-y-2">
              <div>
                <div className="lp-suave">Custo por km</div>
                <div className="resumo-valor">R$ 1,70</div>
              </div>
              <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-sm">
                {SERIES.map((s) => (
                  <span key={s.rotulo} className="flex items-center gap-2">
                    <span className="amostra" style={{ background: s.cor }} />
                    {s.rotulo}
                  </span>
                ))}
              </div>
            </div>
            <div role="img" aria-label="Exemplo de gráfico de custo mensal, de julho a dezembro" className="lp-grafico">
              {CUSTO_MENSAL.map((c) => (
                <div key={c.mes}>
                  <div className="lp-grafico-pilha">
                    {c.partes.map((altura, i) => (
                      <span key={SERIES[i].rotulo} style={{ height: altura, background: SERIES[i].cor }} />
                    ))}
                  </div>
                  <span className="lp-suave text-sm">{c.mes}</span>
                </div>
              ))}
            </div>
          </div>
        </Recurso>

        <Recurso titulo="O motorista lança do celular" texto="Abre a rota, abastece e encerra. O odômetro sobe junto.">
          <div className="lp-celular">
            <div>
              <div className="flex items-center justify-between gap-2">
                <strong className="lp-demo-titulo">Minha rota</strong>
                <span className="tag tag-accent">Em rota</span>
              </div>
              <div className="lp-trajeto">
                <span>Joinville</span>
                <strong>Curitiba</strong>
              </div>
              <div className="lp-celular-dados">
                <div>
                  <div className="lp-suave text-sm">Distância</div>
                  <strong>130 km</strong>
                </div>
                <div>
                  <div className="lp-suave text-sm">Previsão</div>
                  <strong>1 h 55 min</strong>
                </div>
              </div>
              <span className="btn btn-primary w-full" aria-hidden="true">
                Encerrar rota
              </span>
            </div>
          </div>
        </Recurso>

        <Recurso titulo="Saiba quem está na rua" texto="Quem está em rota, quem está livre e quem dirigiu por último.">
          <div className="card lp-recurso-card px-[18px] py-1">
            {FROTA_AGORA.map((v) => (
              <div key={v.veiculo} className="lp-linha">
                <div>
                  <strong>{v.veiculo}</strong>
                  <div className="lp-suave">{v.motorista}</div>
                </div>
                <span className={v.emRota ? 'tag tag-accent' : 'tag tag-success'}>{v.emRota ? 'Em rota' : 'Disponível'}</span>
              </div>
            ))}
          </div>
        </Recurso>

        <Recurso
          largo
          titulo="Conclua a manutenção e pronto"
          texto="Informe a quilometragem e o custo. O odômetro, o histórico e o custo do mês se atualizam juntos."
        >
          <div className="card lp-recurso-card px-5 py-1">
            <div className="lp-linha">
              <div>
                <strong>Troca de óleo</strong>
                <div className="lp-suave">Caminhão Baú 2</div>
              </div>
              <span className="lp-sim">
                <CheckIcon size={20} />
                Concluída hoje
              </span>
            </div>
            <div className="lp-linha">
              Odômetro do veículo <strong>87.410 km</strong>
            </div>
            <div className="lp-linha">
              Histórico <strong>1 nova manutenção</strong>
            </div>
            <div className="lp-linha">
              Custo do mês <strong>+ R$ 380</strong>
            </div>
          </div>
        </Recurso>
      </div>
    </section>
  )
}

function ComoFunciona() {
  return (
    <section id="como-funciona" className="lp-wrap lp-secao">
      <h2>Do primeiro contato ao painel em uma semana</h2>
      <ol className="lp-passos">
        {PASSOS.map((p, i) => (
          <li key={p.titulo}>
            <span className="lp-passo-numero">{i + 1}</span>
            <h3>{p.titulo}</h3>
            <p>{p.texto}</p>
          </li>
        ))}
      </ol>
    </section>
  )
}

function CelulaDaMatriz({ valor }: { valor: boolean | string }) {
  return (
    <td>
      <span className={valor ? 'lp-sim' : 'lp-nao'}>
        {valor ? <CheckIcon size={18} /> : <XIcon size={18} />}
        <span>{typeof valor === 'string' ? valor : valor ? 'Sim' : 'Não'}</span>
      </span>
    </td>
  )
}

function Permissoes() {
  return (
    <section id="permissoes" className="lp-wrap lp-secao lp-secao-dupla">
      <div className="lp-coluna-menor">
        <h2>Cada pessoa faz só o que deve</h2>
        <ul className="lp-garantias">
          {GARANTIAS.map((g) => (
            <li key={g.titulo}>
              <CheckIcon size={22} />
              <div>
                <strong>{g.titulo}</strong>
                <div>{g.texto}</div>
              </div>
            </li>
          ))}
        </ul>
      </div>
      <div className="lp-coluna-maior">
        <Rolagem rotulo="Matriz de permissões por papel">
          <table className="table lp-matriz">
            <thead>
              <tr>
                <th scope="col">Ação</th>
                <th scope="col">Admin</th>
                <th scope="col">Supervisor</th>
                <th scope="col">Operador</th>
                <th scope="col">Motorista</th>
              </tr>
            </thead>
            <tbody>
              {MATRIZ.map((m) => (
                <tr key={m.acao}>
                  <th scope="row">{m.acao}</th>
                  {PAPEIS_DA_MATRIZ.map((papel) => (
                    <CelulaDaMatriz key={papel} valor={m[papel]} />
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </Rolagem>
      </div>
    </section>
  )
}

function Duvidas() {
  return (
    <section id="duvidas" className="lp-wrap lp-secao lp-secao-dupla lp-secao-topo">
      <h2 className="lp-coluna-menor">Dúvidas comuns</h2>
      <div className="lp-coluna-maior lp-duvidas">
        {DUVIDAS.map((d) => (
          <details key={d.p}>
            <summary>
              {d.p}
              <PlusIcon size={20} aria-hidden="true" />
            </summary>
            <p>{d.r}</p>
          </details>
        ))}
      </div>
    </section>
  )
}

const FORM_VAZIO = { nome: '', empresa: '', email: '', frota: '' }

/**
 * Não existe endpoint público na API, então o pedido abre no cliente de e-mail do visitante.
 * Como não dá para saber se ele abriu, a confirmação não afirma isso: diz o que era para
 * acontecer e oferece a saída.
 */
function FormularioDemonstracao() {
  const [form, setForm] = useState(FORM_VAZIO)
  const [enviado, setEnviado] = useState(false)

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    const corpo = [
      `Nome: ${form.nome}`,
      `Empresa: ${form.empresa}`,
      `E-mail: ${form.email}`,
      `Tamanho da frota: ${form.frota}`,
    ].join('\n')
    window.location.href = `${LINK_EMAIL}?subject=${encodeURIComponent(
      'Pedido de demonstração — Frota 360',
    )}&body=${encodeURIComponent(corpo)}`
    setEnviado(true)
  }

  return (
    <form className="lp-form" onSubmit={handleSubmit}>
      <h3>Pedir uma demonstração</h3>
      {enviado ? (
        <p role="status">
          Seu programa de e-mail deve ter aberto com os dados preenchidos — é só enviar. Se nada abriu, escreva para{' '}
          <a href={LINK_EMAIL}>{EMAIL}</a> ou <a href={LINK_WHATS}>chame no WhatsApp</a>. A gente responde no mesmo dia
          útil.
        </p>
      ) : (
        <>
          <div className="field">
            <label htmlFor="demoNome">Seu nome</label>
            <input
              id="demoNome"
              className="input"
              type="text"
              required
              autoComplete="name"
              value={form.nome}
              onChange={(e) => setForm({ ...form, nome: e.target.value })}
            />
          </div>
          <div className="field">
            <label htmlFor="demoEmpresa">Empresa</label>
            <input
              id="demoEmpresa"
              className="input"
              type="text"
              required
              autoComplete="organization"
              value={form.empresa}
              onChange={(e) => setForm({ ...form, empresa: e.target.value })}
            />
          </div>
          <div className="field">
            <label htmlFor="demoEmail">E-mail de trabalho</label>
            <input
              id="demoEmail"
              className="input"
              type="email"
              required
              autoComplete="email"
              value={form.email}
              onChange={(e) => setForm({ ...form, email: e.target.value })}
            />
          </div>
          <div className="field">
            <label htmlFor="demoFrota">Tamanho da frota</label>
            <select
              id="demoFrota"
              className="input"
              required
              value={form.frota}
              onChange={(e) => setForm({ ...form, frota: e.target.value })}
            >
              <option value="">Selecione…</option>
              {TAMANHOS_FROTA.map((t) => (
                <option key={t}>{t}</option>
              ))}
            </select>
          </div>
          <button type="submit" className="lp-btn lp-btn-g lp-btn-acao">
            Ver com a minha frota
          </button>
          <span className="lp-suave text-sm">Usamos seus dados só para entrar em contato.</span>
        </>
      )}
    </form>
  )
}

function Chamada() {
  return (
    <section id="demonstracao" className="lp-moldura lp-secao">
      <div className="lp-chamada">
        <div className="lp-wrap lp-secao-dupla">
          <div className="lp-chamada-texto">
            <h2>Não espere o próximo caminhão parar.</h2>
            <p>Em 20 minutos você conta como controla a frota hoje e vê o painel funcionando.</p>
            <a href={LINK_WHATS} className="lp-btn lp-btn-g lp-btn-hero">
              <WhatsappIcon size={20} />
              Prefiro o WhatsApp
            </a>
          </div>
          <FormularioDemonstracao />
        </div>
      </div>
    </section>
  )
}

function Rodape() {
  return (
    <footer className="lp-wrap lp-rodape">
      <strong>Frota 360</strong>
      <Link to="/login">Entrar</Link>
      <a href={LINK_EMAIL}>{EMAIL}</a>
      <span>© {new Date().getFullYear()} Frota 360</span>
      <div className="lp-so-estreito">
        <SeletorTema />
      </div>
    </footer>
  )
}

export function LandingPage() {
  const raizRef = useRef<HTMLDivElement>(null)
  useRevelarSecoes(raizRef)

  return (
    <div className="lp" ref={raizRef}>
      <Hero />
      <DemonstracaoInterativa />
      <Comparativo />
      <Recursos />
      <ComoFunciona />
      <Permissoes />
      <Duvidas />
      <Chamada />
      <Rodape />
    </div>
  )
}

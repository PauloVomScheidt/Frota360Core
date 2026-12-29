import { useRef, useState, type ChangeEvent } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { mensagensDeErro } from '../api/errors'
import { importacaoApi } from '../api/importacao'
import type {
  AbaConferidaResponse,
  ImportacaoConcluidaResponse,
  ImportacaoConferidaResponse,
  SituacaoDaLinhaImportada,
} from '../api/types'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { AppLayout, ErrorList, PageHeader } from '../components/AppLayout'
import { Bloco, FiltroPilulas } from '../components/Blocos'
import { Paginacao } from '../components/Table'
import { erroDaPlanilha, lerEmBase64 } from '../lib/arquivo'
import { usePaginacao } from '../lib/paginacao'

const mutedText = 'var(--color-text-muted)'

const SITUACAO: Record<SituacaoDaLinhaImportada, { rotulo: string; classe: string; ordem: number }> = {
  Erro: { rotulo: 'Corrigir', classe: 'tag tag-danger', ordem: 0 },
  Nova: { rotulo: 'Nova', classe: 'tag tag-accent', ordem: 1 },
  Ignorada: { rotulo: 'Ignorada', classe: 'tag tag-neutral', ordem: 2 },
}

const contar = (n: number, um: string, varios: string) => `${n} ${n === 1 ? um : varios}`

function LinhasDaAba({ aba }: { aba: AbaConferidaResponse }) {
  const linhas = [...aba.linhas].sort((a, b) => SITUACAO[a.situacao].ordem - SITUACAO[b.situacao].ordem)
  const p = usePaginacao(linhas)

  return (
    <>
      <div className="card card-rolavel">
        <table className="table">
          <thead>
            <tr>
              <th>Linha</th>
              <th>Registro</th>
              <th>Situação</th>
              <th>Detalhe</th>
            </tr>
          </thead>
          <tbody>
            {linhas.length === 0 && (
              <tr>
                <td colSpan={4} style={{ color: mutedText }}>
                  Nenhuma linha preenchida nesta aba.
                </td>
              </tr>
            )}
            {p.itensDaPagina.map((linha) => (
              <tr key={linha.numero}>
                <td className="tabular-nums">{linha.numero}</td>
                <td className="font-semibold">{linha.identificacao || '—'}</td>
                <td>
                  <span className={SITUACAO[linha.situacao].classe}>{SITUACAO[linha.situacao].rotulo}</span>
                </td>
                <td>
                  {linha.mensagens.map((mensagem) => (
                    <div key={mensagem}>{mensagem}</div>
                  ))}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <Paginacao {...p} />
    </>
  )
}

function Conferencia({
  conferida,
  importando,
  onImportar,
}: {
  conferida: ImportacaoConferidaResponse
  importando: boolean
  onImportar: () => void
}) {
  const { abas } = conferida
  const comErro = abas.reduce((total, a) => total + a.comErro, 0)
  const novas = abas.reduce((total, a) => total + a.novas, 0)
  const [nomeDaAba, setNomeDaAba] = useState(() => (abas.find((a) => a.comErro > 0) ?? abas.find((a) => a.novas > 0) ?? abas[0]).nome)
  const aba = abas.find((a) => a.nome === nomeDaAba) ?? abas[0]

  return (
    <>
      <div
        role="status"
        className={`aviso ${comErro > 0 ? '' : 'aviso-info'} flex flex-wrap items-center justify-between gap-3`}
      >
        <span>
          {comErro > 0 ? (
            <>
              <strong>{contar(comErro, 'linha para corrigir', 'linhas para corrigir')}.</strong> Nada é gravado enquanto
              houver erro. Corrija no Excel, salve e escolha o arquivo de novo.
            </>
          ) : novas > 0 ? (
            <>
              <strong>{contar(novas, 'linha pronta', 'linhas prontas')} para importar.</strong> Confira abaixo antes de
              confirmar.
            </>
          ) : (
            <strong>Nada novo para importar: tudo o que está na planilha já existe no sistema.</strong>
          )}
        </span>
        {conferida.podeImportar && (
          <button type="button" className="btn btn-primary" onClick={onImportar} disabled={importando}>
            {importando ? 'Importando…' : 'Importar'}
          </button>
        )}
      </div>

      <Bloco
        titulo="Conferência"
        acoes={
          <FiltroPilulas
            rotulo="Aba da planilha"
            valor={aba.nome}
            onMudar={setNomeDaAba}
            opcoes={abas.map((a) => ({ valor: a.nome, rotulo: a.nome, quantidade: a.linhas.length }))}
          />
        }
      >
        <LinhasDaAba key={aba.nome} aba={aba} />
      </Bloco>
    </>
  )
}

function Resultado({ resultado }: { resultado: ImportacaoConcluidaResponse }) {
  const { veiculos, manutencoes, convitesEnviados, convitesNaoEnviados } = resultado
  const partes = [
    veiculos > 0 && contar(veiculos, 'veículo', 'veículos'),
    manutencoes > 0 && contar(manutencoes, 'manutenção', 'manutenções'),
    convitesEnviados > 0 && contar(convitesEnviados, 'convite enviado', 'convites enviados'),
  ].filter(Boolean)

  return (
    <>
      {partes.length > 0 && (
        <p role="status" className="aviso aviso-info m-0">
          <strong>Importação concluída:</strong> {partes.join(', ')}.
        </p>
      )}
      {convitesNaoEnviados.length > 0 && (
        <div role="alert" className="aviso">
          <strong>
            {contar(convitesNaoEnviados.length, 'convite não foi enviado', 'convites não foram enviados')}.
          </strong>{' '}
          Importe a mesma planilha de novo para tentar só estes:
          <ul className="mb-0">
            {convitesNaoEnviados.map((c) => (
              <li key={c.linha}>
                Linha {c.linha}, {c.email}: {c.motivo}
              </li>
            ))}
          </ul>
        </div>
      )}
    </>
  )
}

export function ImportarPage() {
  const user = useSession()
  const queryClient = useQueryClient()
  const campo = useRef<HTMLInputElement>(null)
  const [nomeDoArquivo, setNomeDoArquivo] = useState('')
  const [erroLocal, setErroLocal] = useState<string | null>(null)

  const modeloMutation = useMutation({ mutationFn: importacaoApi.baixarModelo })
  const conferirMutation = useMutation({
    mutationFn: async (arquivo: File) => {
      const base64 = await lerEmBase64(arquivo)
      return { base64, conferida: await importacaoApi.conferir(base64) }
    },
  })
  const importarMutation = useMutation({
    mutationFn: importacaoApi.importar,
    onSuccess: () => {
      conferirMutation.reset()
      setNomeDoArquivo('')
      // A importação mexe em veículos, odômetros, manutenções, custos e convites.
      queryClient.invalidateQueries()
    },
  })

  function escolher(e: ChangeEvent<HTMLInputElement>) {
    const arquivo = e.target.files?.[0]
    // Sem isto, escolher de novo o mesmo arquivo já corrigido não dispara o evento.
    e.target.value = ''
    if (!arquivo) return

    conferirMutation.reset()
    importarMutation.reset()
    setNomeDoArquivo(arquivo.name)

    const erro = erroDaPlanilha(arquivo)
    setErroLocal(erro)
    if (!erro) conferirMutation.mutate(arquivo)
  }

  const erros = [
    ...(erroLocal ? [erroLocal] : []),
    ...(modeloMutation.error ? mensagensDeErro(modeloMutation.error, 'Não foi possível baixar o modelo.') : []),
    ...(conferirMutation.error ? mensagensDeErro(conferirMutation.error, 'Não foi possível conferir a planilha.') : []),
    ...(importarMutation.error ? mensagensDeErro(importarMutation.error, 'Não foi possível importar a planilha.') : []),
  ]
  const conferencia = conferirMutation.data
  const ocupado = conferirMutation.isPending || importarMutation.isPending

  return (
    <AppLayout>
      <PageHeader
        titulo="Importar planilha"
        subtitulo="Traga veículos, manutenções e motoristas do Excel de uma vez. Nada é gravado antes de você conferir."
      />

      <div className="card card-solto card-filtros" style={{ alignItems: 'stretch', gap: 32 }}>
        <div className="min-w-[240px] flex-1">
          <h2 className="m-0 text-base font-semibold">1. Preencha o modelo</h2>
          <p className="mt-1 mb-3 text-sm" style={{ color: mutedText }}>
            Comece pela aba “Leia antes”. Preencha só as abas verdes de que precisar.
            {!pode.gerenciarConvites(user?.role) && ' A aba Motoristas só é importada pelo Admin.'}
          </p>
          <button
            type="button"
            className="btn btn-secondary"
            onClick={() => modeloMutation.mutate()}
            disabled={modeloMutation.isPending}
          >
            {modeloMutation.isPending ? 'Baixando…' : 'Baixar modelo'}
          </button>
        </div>
        <div className="min-w-[240px] flex-1">
          <h2 className="m-0 text-base font-semibold">2. Envie para conferir</h2>
          <p className="mt-1 mb-3 text-sm" style={{ color: mutedText }}>
            {nomeDoArquivo || 'Arquivo .xlsx de até 2 MB, com até 1.000 linhas por aba e sem fórmulas.'}
          </p>
          <input
            ref={campo}
            type="file"
            accept=".xlsx"
            aria-label="Planilha para importar"
            className="sr-only"
            tabIndex={-1}
            onChange={escolher}
          />
          <button type="button" className="btn btn-primary" onClick={() => campo.current?.click()} disabled={ocupado}>
            {conferirMutation.isPending ? 'Conferindo…' : 'Escolher planilha'}
          </button>
        </div>
      </div>

      <ErrorList mensagens={erros} />

      {importarMutation.data && <Resultado resultado={importarMutation.data} />}

      {conferencia && (
        <Conferencia
          conferida={conferencia.conferida}
          importando={importarMutation.isPending}
          onImportar={() => importarMutation.mutate(conferencia.base64)}
        />
      )}
    </AppLayout>
  )
}

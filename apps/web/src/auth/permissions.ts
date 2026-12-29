import type { Role } from '../api/types'

export const ROLES: Role[] = ['Admin', 'Supervisor', 'Operador', 'Motorista']

export const DESCRICAO_ROLE: Record<Role, string> = {
  Admin: 'Acesso total: único a administrar usuários, convites e auditoria.',
  Supervisor: 'Cadastro completo: cria, edita e exclui veículos, rotas, manutenções e catálogos.',
  Operador: 'Visualiza a frota e gerencia rotas.',
  Motorista: 'Abre e encerra as próprias rotas; vê veículos e manutenções sem editar.',
}

/** Todos os papéis menos o motorista — quem opera o painel da frota. */
const gestao = (role?: Role) => role !== undefined && role !== 'Motorista'

/**
 * Matriz de permissões da API (§5 do CONTEXTO). O servidor é a autoridade —
 * isto existe só para não oferecer ao usuário ações que resultariam em 403.
 *
 * As entradas `ver*` são **por tela**, não um gate único de "painel": o motorista
 * enxerga veículos e manutenções, então um booleano só de "é gestão" seria mentira.
 */
export const pode = {
  gerenciarUsuarios: (role?: Role) => role === 'Admin',
  gerenciarConvites: (role?: Role) => role === 'Admin',
  /** Trilha de auditoria (`/auditoria`): só o Admin enxerga o que a equipe alterou. */
  verAuditoria: (role?: Role) => role === 'Admin',
  editarCadastros: (role?: Role) => role === 'Admin' || role === 'Supervisor',
  /**
   * Excluir acompanha editar: em toda tela de gestão, quem cadastra também apaga. O que
   * segue exclusivo do Admin são as telas dele — usuários, convites e auditoria.
   */
  excluir: (role?: Role) => role === 'Admin' || role === 'Supervisor',

  // ----- Visibilidade de tela -----
  verDashboard: gestao,
  verMotoristas: gestao,
  verRotas: gestao,
  /** Leitura da frota: o motorista escolhe o veículo ao abrir rota e consulta o odômetro. */
  verVeiculos: (role?: Role) => role !== undefined,
  /** Dossiê do veículo (RN39), nas duas versões. */
  verDossie: gestao,
  /** Leitura do plano de manutenção: ele precisa saber o estado do veículo que vai pegar. */
  verManutencoes: (role?: Role) => role !== undefined,
  /** Tela `/minhas-rotas`: a única exclusiva do motorista. */
  verMinhasRotas: (role?: Role) => role === 'Motorista',
  /**
   * Abastecimento é a única tela que **todo mundo lê e escreve**: quem abastece na estrada
   * é o motorista, no pátio é o operador. O recorte de quem vê o quê é do servidor — a
   * gestão recebe a frota inteira, o motorista só os próprios lançamentos.
   */
  verAbastecimentos: (role?: Role) => role !== undefined,
  /**
   * Tela `/custos`: a visão consolidada do que a frota gasta. Só gestão — o endpoint devolve
   * totais da frota inteira, que é justamente o que o motorista não pode ver (a API já
   * esconde dele o custo da manutenção).
   */
  verCustos: gestao,
  /** Tela `/indicadores` (RN32, RN34 a RN37); as metas são da empresa, e só o Admin as muda. */
  verIndicadores: gestao,
  alterarMetas: (role?: Role) => role === 'Admin',
  /** Tela `/despesas`: custos avulsos (pedágio, multa, IPVA). Lançamento administrativo. */
  verDespesas: gestao,
  /** Tela `/documentos`. O motorista vê só a validade da própria CNH, em `/perfil`. */
  verDocumentos: gestao,

  /** Tela `/importar`. A aba de motoristas depende também de `gerenciarConvites`. */
  importarPlanilha: (role?: Role) => role === 'Admin' || role === 'Supervisor',

  // ----- Ações -----
  /** Resumo semanal por e-mail (RN25). Espelha `Roles.RecebemResumoSemanal`. */
  receberResumoSemanal: (role?: Role) => role === 'Admin' || role === 'Supervisor',
  /** Cadastrar, editar e encerrar rota na tela de gestão (`/rotas`). */
  editarRotas: gestao,
  /** Explicar os km sem rota (RN31); o Operador só os vê. */
  explicarKmSemRota: (role?: Role) => role === 'Admin' || role === 'Supervisor',
  /** Criar, editar e concluir manutenções — mesma régua de veículos. */
  editarManutencoes: (role?: Role) => role === 'Admin' || role === 'Supervisor',
  /** Manter o catálogo de tipos de manutenção (todos podem apenas visualizar). */
  editarTiposManutencao: (role?: Role) => role === 'Admin' || role === 'Supervisor',
  /**
   * Lançar e corrigir abastecimento — todos os papéis. O servidor é quem barra corrigir o
   * lançamento de outra pessoa (404 para o motorista), não esta entrada.
   */
  lancarAbastecimento: (role?: Role) => role !== undefined,
  /** Dar por conferido o aviso de um abastecimento (RN29); o Operador só o vê. */
  conferirAbastecimento: (role?: Role) => role === 'Admin' || role === 'Supervisor',
  /** Lançar e corrigir despesa — toda a gestão, Operador incluído. */
  lancarDespesa: gestao,
  /** Cadastrar e renovar documentos — mesma régua de veículos. */
  editarDocumentos: (role?: Role) => role === 'Admin' || role === 'Supervisor',
  /** Manter o catálogo de tipos de despesa (todos da gestão apenas visualizam). */
  editarTiposDespesa: (role?: Role) => role === 'Admin' || role === 'Supervisor',
  /**
   * Manter o catálogo de combustíveis e a rede credenciada. Só a **tela** é restrita: a
   * leitura dos dois catálogos é aberta a todos os papéis na API, porque o motorista
   * precisa deles para preencher o formulário de abastecimento.
   */
  editarTiposCombustivel: (role?: Role) => role === 'Admin' || role === 'Supervisor',
  /** Aqui a leitura também é só da gestão: o motorista recebe o nome pronto na lista de veículos. */
  editarCategoriasVeiculo: (role?: Role) => role === 'Admin' || role === 'Supervisor',
  editarPostos: (role?: Role) => role === 'Admin' || role === 'Supervisor',
}

/**
 * Para onde mandar alguém que acabou de entrar — ou que caiu numa rota fechada
 * para o papel dele. O motorista não tem acesso ao painel de gestão, então
 * redirecioná-lo para `/dashboard` viraria um pingue-pongue entre guards.
 */
export function rotaInicial(role?: Role): string {
  return pode.verMinhasRotas(role) ? '/minhas-rotas' : '/dashboard'
}

import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom'
import { ImportarPage } from './pages/ImportarPage'
import { LandingPage } from './pages/LandingPage'
import { LoginPage } from './pages/LoginPage'
import { ForgotPasswordPage } from './pages/ForgotPasswordPage'
import { ResetPasswordPage } from './pages/ResetPasswordPage'
import { AcceptInvitePage } from './pages/AcceptInvitePage'
import { DashboardPage } from './pages/DashboardPage'
import { MotoristasPage } from './pages/MotoristasPage'
import { DossieDoVeiculoPage } from './pages/DossieDoVeiculoPage'
import { VeiculosPage } from './pages/VeiculosPage'
import { RotasPage } from './pages/RotasPage'
import { MinhasRotasPage } from './pages/MinhasRotasPage'
import { ManutencoesPage } from './pages/ManutencoesPage'
import { TiposManutencaoPage } from './pages/TiposManutencaoPage'
import { UsuariosPage } from './pages/UsuariosPage'
import { ConvitesPage } from './pages/ConvitesPage'
import { AuditoriaPage } from './pages/AuditoriaPage'
import { AbastecimentosPage } from './pages/AbastecimentosPage'
import { CustosPage } from './pages/CustosPage'
import { CustoPorKmPage } from './pages/CustoPorKmPage'
import { IndicadoresPage } from './pages/IndicadoresPage'
import { ManutencaoNoPrazoPage } from './pages/ManutencaoNoPrazoPage'
import { PrecoDoCombustivelPage } from './pages/PrecoDoCombustivelPage'
import { UsoDaFrotaPage } from './pages/UsoDaFrotaPage'
import { DespesasPage } from './pages/DespesasPage'
import { DocumentosPage } from './pages/DocumentosPage'
import { TiposDespesaPage } from './pages/TiposDespesaPage'
import { CategoriasVeiculoPage } from './pages/CategoriasVeiculoPage'
import { TiposCombustivelPage } from './pages/TiposCombustivelPage'
import { PostosPage } from './pages/PostosPage'
import { PerfilPage } from './pages/PerfilPage'
import { RequireAuth, RequirePode } from './components/RequireAuth'
import { pode } from './auth/permissions'

export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        {/* Públicas — as duas últimas são destino dos links enviados por e-mail. */}
        <Route path="/" element={<LandingPage />} />
        <Route path="/login" element={<LoginPage />} />
        <Route path="/esqueci-senha" element={<ForgotPasswordPage />} />
        <Route path="/redefinir-senha" element={<ResetPasswordPage />} />
        <Route path="/convite" element={<AcceptInvitePage />} />

        {/* Cada tela declara a própria permissão: o motorista vê parte do painel
            (veículos e manutenções, só leitura), então não há um bloco único. */}
        <Route element={<RequireAuth />}>
          {/* Única tela sem `RequirePode`: editar o próprio cadastro é direito de qualquer
              autenticado, o Motorista inclusive — é justamente ele quem tem CPF. */}
          <Route path="/perfil" element={<PerfilPage />} />

          <Route element={<RequirePode permitido={pode.verDashboard} />}>
            <Route path="/dashboard" element={<DashboardPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.verMotoristas} />}>
            <Route path="/motoristas" element={<MotoristasPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.verVeiculos} />}>
            <Route path="/veiculos" element={<VeiculosPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.verDossie} />}>
            <Route path="/veiculos/:id/dossie" element={<DossieDoVeiculoPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.verRotas} />}>
            <Route path="/rotas" element={<RotasPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.verManutencoes} />}>
            <Route path="/manutencoes" element={<ManutencoesPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.verAbastecimentos} />}>
            <Route path="/abastecimentos" element={<AbastecimentosPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.verDespesas} />}>
            <Route path="/despesas" element={<DespesasPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.verDocumentos} />}>
            <Route path="/documentos" element={<DocumentosPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.verCustos} />}>
            <Route path="/custos" element={<CustosPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.verIndicadores} />}>
            <Route path="/indicadores" element={<IndicadoresPage />} />
            <Route path="/indicadores/manutencao" element={<ManutencaoNoPrazoPage />} />
            <Route path="/indicadores/combustivel" element={<PrecoDoCombustivelPage />} />
            <Route path="/indicadores/uso" element={<UsoDaFrotaPage />} />
            <Route path="/indicadores/custo-por-km" element={<CustoPorKmPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.verMinhasRotas} />}>
            <Route path="/minhas-rotas" element={<MinhasRotasPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.editarTiposManutencao} />}>
            <Route path="/tipos-manutencao" element={<TiposManutencaoPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.editarTiposDespesa} />}>
            <Route path="/tipos-despesa" element={<TiposDespesaPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.editarCategoriasVeiculo} />}>
            <Route path="/categorias-veiculo" element={<CategoriasVeiculoPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.editarTiposCombustivel} />}>
            <Route path="/tipos-combustivel" element={<TiposCombustivelPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.editarPostos} />}>
            <Route path="/postos" element={<PostosPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.importarPlanilha} />}>
            <Route path="/importar" element={<ImportarPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.gerenciarUsuarios} />}>
            <Route path="/usuarios" element={<UsuariosPage />} />
            <Route path="/convites" element={<ConvitesPage />} />
          </Route>
          <Route element={<RequirePode permitido={pode.verAuditoria} />}>
            <Route path="/auditoria" element={<AuditoriaPage />} />
          </Route>
        </Route>

        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </BrowserRouter>
  )
}

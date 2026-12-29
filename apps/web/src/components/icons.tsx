import type { ReactNode, SVGProps } from 'react'

type IconProps = SVGProps<SVGSVGElement> & { size?: number }

function Icon({ size = 18, children, ...props }: IconProps & { children: ReactNode }) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth={1.7}
      strokeLinecap="round"
      strokeLinejoin="round"
      {...props}
    >
      {children}
    </svg>
  )
}

export const EyeIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M1 12s4-7 11-7 11 7 11 7-4 7-11 7-11-7-11-7Z" />
    <circle cx={12} cy={12} r={3} />
  </Icon>
)

export const EyeOffIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M3 3l18 18" />
    <path d="M10.6 10.6a3 3 0 0 0 4.24 4.24" />
    <path d="M6.6 6.7C4 8.3 2 12 2 12s4 7 11 7c1.7 0 3.2-.4 4.5-1" />
    <path d="M17.4 17.3C20 15.7 22 12 22 12s-1-1.8-2.7-3.5" />
  </Icon>
)

export const ArrowLeftIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M19 12H5" />
    <path d="M11 18l-6-6 6-6" />
  </Icon>
)

export const ChevronDownIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M6 9l6 6 6-6" />
  </Icon>
)

export const LogoutIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4" />
    <path d="M16 17l5-5-5-5" />
    <path d="M21 12H9" />
  </Icon>
)

export const SearchIcon = (p: IconProps) => (
  <Icon {...p}>
    <circle cx={11} cy={11} r={7} />
    <path d="M21 21l-4.3-4.3" />
  </Icon>
)

export const EmpresaIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M3 21h18" />
    <path d="M5 21V4h9v17" />
    <path d="M14 9h5v12" />
    <path d="M8 8h3M8 12h3M8 16h3" />
  </Icon>
)

export const TruckIcon = (p: IconProps) => (
  <Icon {...p}>
    <rect x={1} y={9} width={15} height={8} />
    <path d="M16 13h3l3 3v2h-6" />
    <circle cx={6} cy={19} r={1.6} />
    <circle cx={17.5} cy={19} r={1.6} />
  </Icon>
)

export const WrenchIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M14.7 6.3a1 1 0 0 0 1.4 0l1.6-1.6a1 1 0 0 0 0-1.4L16.4 2a5 5 0 1 0-6.4 6.4l-8 8a2 2 0 1 0 2.8 2.8l8-8a5 5 0 0 0 1.9-4.9Z" />
  </Icon>
)

export const UsersIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2" />
    <circle cx={9} cy={7} r={4} />
    <path d="M23 21v-2a4 4 0 0 0-3-3.87" />
    <path d="M16 3.13a4 4 0 0 1 0 7.75" />
  </Icon>
)

export const RouteIcon = (p: IconProps) => (
  <Icon {...p}>
    <circle cx={6} cy={19} r={3} />
    <path d="M9 19h8.5a3.5 3.5 0 0 0 0-7h-11a3.5 3.5 0 0 1 0-7H15" />
    <circle cx={18} cy={5} r={3} />
  </Icon>
)

export const GridIcon = (p: IconProps) => (
  <Icon {...p}>
    <rect x={3} y={3} width={7} height={7} />
    <rect x={14} y={3} width={7} height={7} />
    <rect x={3} y={14} width={7} height={7} />
    <rect x={14} y={14} width={7} height={7} />
  </Icon>
)

export const IndicadorIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M4 17a8 8 0 0116 0" />
    <path d="M12 17l4-5" />
  </Icon>
)

export const MailIcon = (p: IconProps) => (
  <Icon {...p}>
    <rect x={2} y={4} width={20} height={16} />
    <path d="m2 6 10 7 10-7" />
  </Icon>
)

export const ChevronLeftIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M15 18l-6-6 6-6" />
  </Icon>
)

export const ChevronRightIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M9 18l6-6-6-6" />
  </Icon>
)

export const WhatsappIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M12 4a8 8 0 0 1 8 8c0 4.4-3.6 8-8 8a7.9 7.9 0 0 1-4-1.1L4 20l1.2-4A7.9 7.9 0 0 1 4 12a8 8 0 0 1 8-8Z" />
    <path d="M9 9.5c0 3 2.5 5.5 5.5 5.5" />
  </Icon>
)

export const PencilIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M16.5 3.5a2.12 2.12 0 0 1 3 3L7.5 18.5 3 20l1.5-4.5 12-12Z" />
    <path d="M14.5 5.5l4 4" />
  </Icon>
)

export const TrashIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M3 6h18" />
    <path d="M8 6V4h8v2" />
    <path d="M5 6v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V6" />
    <path d="M10 11v6M14 11v6" />
  </Icon>
)

export const CheckIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M20 6L9 17l-5-5" />
  </Icon>
)

export const XIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M18 6L6 18M6 6l12 12" />
  </Icon>
)

export const ClipboardIcon = (p: IconProps) => (
  <Icon {...p}>
    <rect x={4} y={4} width={16} height={17} />
    <path d="M8 4V2.5h8V4" />
    <path d="M8 10h8M8 14h8M8 18h5" />
  </Icon>
)

/** Bomba de combustível — abastecimento. */
export const FuelIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M3 22V4a2 2 0 0 1 2-2h6a2 2 0 0 1 2 2v18" />
    <path d="M2 22h12" />
    <path d="M4 9h8" />
    <path d="M17 22V12a2 2 0 0 0-2-2h-2" />
    <path d="M17 12V7l3 2v9a2 2 0 0 1-3 1.7" />
  </Icon>
)

export const DocumentoIcon = (p: IconProps) => (
  <Icon {...p}>
    <rect x={3} y={5} width={18} height={14} rx={2} />
    <circle cx={8.5} cy={11} r={2} />
    <path d="M5.5 16a3 3 0 0 1 6 0M14 10h4M14 14h4" />
  </Icon>
)

/** Recibo com linhas — despesas avulsas. */
export const ReciboIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M5 3v18l2.5-1.5L10 21l2-1.5L14 21l2.5-1.5L19 21V3z" />
    <path d="M8.5 8h7" />
    <path d="M8.5 12h7" />
    <path d="M8.5 16h4" />
  </Icon>
)

/** Cifrão em círculo — custos. */
export const DinheiroIcon = (p: IconProps) => (
  <Icon {...p}>
    <circle cx="12" cy="12" r="9" />
    <path d="M12 6v12" />
    <path d="M14.5 9.5a2.5 2.5 0 0 0-2.5-1.5c-1.4 0-2.5.7-2.5 2s1.1 2 2.5 2 2.5.7 2.5 2-1.1 2-2.5 2a2.5 2.5 0 0 1-2.5-1.5" />
  </Icon>
)

/** Relógio com seta de retorno — histórico/trilha de auditoria. */
export const HistoricoIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M3 12a9 9 0 1 0 3-6.7L3 8" />
    <path d="M3 3v5h5" />
    <path d="M12 7v5l3 2" />
  </Icon>
)

export const MenuIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M4 7h16M4 12h16M4 17h16" />
  </Icon>
)

export const PlusIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M12 5v14M5 12h14" />
  </Icon>
)

export const SolIcon = (p: IconProps) => (
  <Icon {...p}>
    <circle cx={12} cy={12} r={4} />
    <path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4" />
  </Icon>
)

export const LuaIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M20 14.5A8.5 8.5 0 0 1 9.5 4 8.5 8.5 0 1 0 20 14.5Z" />
  </Icon>
)

export const PinIcon = (p: IconProps) => (
  <Icon {...p}>
    <path d="M12 21s7-6.2 7-11.5A7 7 0 0 0 5 9.5C5 14.8 12 21 12 21Z" />
    <circle cx={12} cy={9.5} r={2.5} />
  </Icon>
)

export const PlanilhaIcon = (p: IconProps) => (
  <Icon {...p}>
    <rect x={4} y={3} width={16} height={18} rx={2} />
    <path d="M4 9h16M4 15h16M10 9v12" />
  </Icon>
)

export const MotoristaIcon = (p: IconProps) => (
  <Icon {...p}>
    <circle cx={12} cy={8} r={4} />
    <path d="M5 21a7 7 0 0 1 14 0" />
  </Icon>
)

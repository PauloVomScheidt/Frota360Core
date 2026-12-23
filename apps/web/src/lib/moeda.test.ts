import { describe, expect, it } from 'vitest'
import { exibirMoeda, lerMoeda } from './moeda'

function digitar(teclas: string) {
  return [...teclas].reduce((valor, tecla) => lerMoeda(exibirMoeda(valor) + tecla, valor), '')
}

function apagar(valor: string) {
  return lerMoeda(exibirMoeda(valor).slice(0, -1), valor)
}

describe('digitação da direita para a esquerda', () => {
  it('cada dígito empurra os anteriores', () => {
    expect(exibirMoeda(digitar('5'))).toBe('0,05')
    expect(exibirMoeda(digitar('58'))).toBe('0,58')
    expect(exibirMoeda(digitar('589'))).toBe('5,89')
    expect(exibirMoeda(digitar('123456'))).toBe('1.234,56')
  })

  it('ignora vírgula, ponto e letras', () => {
    expect(digitar('5,89')).toBe('5.89')
    expect(digitar('5.8a9')).toBe('5.89')
    expect(digitar(',')).toBe('')
  })

  it('apagar devolve os dígitos para a direita, até esvaziar', () => {
    expect(apagar('5.89')).toBe('0.58')
    expect(apagar('0.05')).toBe('')
  })

  it('zero é um valor, diferente de vazio', () => {
    expect(digitar('0')).toBe('0.00')
    expect(digitar('05')).toBe('0.05')
    expect(apagar('0.00')).toBe('')
  })

  it('para de aceitar dígitos no limite', () => {
    expect(digitar('1234567899')).toBe('1234567.89')
  })
})

describe('valor já gravado', () => {
  it('completa as casas sem mudar o número', () => {
    expect(exibirMoeda('100')).toBe('100,00')
    expect(exibirMoeda('6.5')).toBe('6,50')
  })

  it('preço com três casas não é arredondado se ninguém mexer nele', () => {
    expect(exibirMoeda('5.899')).toBe('5,899')
  })

  it('ao mexer num preço de três casas, ele passa a duas', () => {
    expect(apagar('5.899')).toBe('5.89')
    expect(lerMoeda('5', '5.899')).toBe('0.05')
  })
})
